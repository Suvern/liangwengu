namespace Liangwengu.Platform

#nowarn "9"

open System
open System.IO
open System.Runtime.InteropServices
open System.Text

type ISecretStore =
    abstract Load: unit -> Result<string option, string>
    abstract Save: secret: string -> Result<unit, string>
    abstract Clear: unit -> Result<unit, string>

module SecretStore =

#if WIN32
    [<Struct; StructLayout(LayoutKind.Sequential)>]
    type private DataBlob =
        val mutable Size: int
        val mutable Data: IntPtr

    [<Literal>]
    let private CryptProtectUiForbidden = 0x1u

    [<DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)>]
    extern bool private CryptProtectData(
        DataBlob& pDataIn,
        string szDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint32 dwFlags,
        DataBlob& pDataOut
    )

    [<DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)>]
    extern bool private CryptUnprotectData(
        DataBlob& pDataIn,
        IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        uint32 dwFlags,
        DataBlob& pDataOut
    )

    [<DllImport("kernel32.dll", SetLastError = true)>]
    extern IntPtr private LocalFree(IntPtr hMem)

    let protectBytes (plain: byte[]) : Result<byte[], string> =
        let handle = GCHandle.Alloc(plain, GCHandleType.Pinned)

        try
            let mutable input =
                DataBlob(Size = plain.Length, Data = handle.AddrOfPinnedObject())

            let mutable output = DataBlob()

            if
                CryptProtectData(
                    &input,
                    "Liangwengu DeepSeek API Key",
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    &output
                )
            then
                try
                    let encrypted = Array.zeroCreate<byte> output.Size
                    Marshal.Copy(output.Data, encrypted, 0, output.Size)
                    Ok encrypted
                finally
                    LocalFree(output.Data) |> ignore
            else
                Error $"DPAPI encrypt failed (Win32 {Marshal.GetLastWin32Error()})"
        finally
            handle.Free()

    let unprotectBytes (encrypted: byte[]) : Result<byte[], string> =
        let handle = GCHandle.Alloc(encrypted, GCHandleType.Pinned)

        try
            let mutable input =
                DataBlob(Size = encrypted.Length, Data = handle.AddrOfPinnedObject())

            let mutable output = DataBlob()

            if
                CryptUnprotectData(
                    &input,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    CryptProtectUiForbidden,
                    &output
                )
            then
                try
                    let plain = Array.zeroCreate<byte> output.Size
                    Marshal.Copy(output.Data, plain, 0, output.Size)
                    Ok plain
                finally
                    LocalFree(output.Data) |> ignore
            else
                Error $"DPAPI decrypt failed (Win32 {Marshal.GetLastWin32Error()})"
        finally
            handle.Free()

    let createWindowsStore (filePath: string) : ISecretStore =
        { new ISecretStore with
            member _.Load() =
                try
                    if not (File.Exists(filePath)) then
                        Ok None
                    else
                        let encrypted = File.ReadAllBytes(filePath)

                        match unprotectBytes encrypted with
                        | Ok plain ->
                            let value = Encoding.UTF8.GetString(plain).Trim()

                            if String.IsNullOrWhiteSpace(value) then
                                Ok None
                            else
                                Ok(Some value)
                        | Error msg -> Error msg
                with ex ->
                    Error ex.Message

            member _.Save(secret: string) =
                try
                    let trimmed = if isNull secret then "" else secret.Trim()

                    if String.IsNullOrWhiteSpace(trimmed) then
                        Error "API Key 不能为空"
                    else
                        let dir = Path.GetDirectoryName(filePath)

                        if not (String.IsNullOrEmpty(dir)) && not (Directory.Exists(dir)) then
                            Directory.CreateDirectory(dir) |> ignore

                        let plain = Encoding.UTF8.GetBytes(trimmed)

                        match protectBytes plain with
                        | Ok encrypted ->
                            let tempPath = $"{filePath}.tmp"
                            File.WriteAllBytes(tempPath, encrypted)
                            File.Move(tempPath, filePath, overwrite = true)
                            Ok()
                        | Error msg -> Error msg
                with ex ->
                    Error ex.Message

            member _.Clear() =
                try
                    if File.Exists(filePath) then
                        File.Delete(filePath)

                    Ok()
                with ex ->
                    Error ex.Message }

    let private defaultKeyPath () =
        let appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        Path.Combine(appData, "liangwengu", "balance-key.bin")

    let createDefault () : ISecretStore = createWindowsStore (defaultKeyPath ())
#else
#if MACOS
    [<Literal>]
    let private SecurityLib = "/System/Library/Frameworks/Security.framework/Security"

    [<Literal>]
    let private CoreFoundationLib =
        "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation"

    [<Literal>]
    let private ErrSecSuccess = 0

    [<Literal>]
    let private ErrSecItemNotFound = -25300

    [<Literal>]
    let private ServiceName = "com.liangwengu.app"

    [<Literal>]
    let private AccountName = "deepseek-api-key"

    [<DllImport(SecurityLib)>]
    extern int private SecKeychainFindGenericPassword(
        IntPtr keychainOrArray,
        uint32 serviceNameLength,
        byte[] serviceName,
        uint32 accountNameLength,
        byte[] accountName,
        uint32& passwordLength,
        IntPtr& passwordData,
        IntPtr& itemRef
    )

    [<DllImport(SecurityLib)>]
    extern int private SecKeychainAddGenericPassword(
        IntPtr keychain,
        uint32 serviceNameLength,
        byte[] serviceName,
        uint32 accountNameLength,
        byte[] accountName,
        uint32 passwordLength,
        byte[] passwordData,
        IntPtr itemRef
    )

    [<DllImport(SecurityLib)>]
    extern int private SecKeychainItemModifyAttributesAndData(
        IntPtr itemRef,
        IntPtr attrList,
        uint32 length,
        byte[] data
    )

    [<DllImport(SecurityLib)>]
    extern int private SecKeychainItemDelete(IntPtr itemRef)

    [<DllImport(SecurityLib)>]
    extern int private SecKeychainItemFreeContent(IntPtr attrList, IntPtr data)

    [<DllImport(CoreFoundationLib)>]
    extern void private CFRelease(IntPtr cf)

    let private serviceBytes = Encoding.UTF8.GetBytes(ServiceName)
    let private accountBytes = Encoding.UTF8.GetBytes(AccountName)

    let createDefault () : ISecretStore =
        { new ISecretStore with
            member _.Load() =
                let mutable pwdLen = 0u
                let mutable pwdData = IntPtr.Zero
                let mutable itemRef = IntPtr.Zero

                let status =
                    SecKeychainFindGenericPassword(
                        IntPtr.Zero,
                        uint32 serviceBytes.Length,
                        serviceBytes,
                        uint32 accountBytes.Length,
                        accountBytes,
                        &pwdLen,
                        &pwdData,
                        &itemRef
                    )

                try
                    if status = ErrSecItemNotFound then
                        Ok None
                    elif status <> ErrSecSuccess then
                        Error $"macOS Keychain load failed (OSStatus {status})"
                    else
                        let bytes = Array.zeroCreate<byte> (int pwdLen)

                        if pwdLen > 0u then
                            Marshal.Copy(pwdData, bytes, 0, int pwdLen)

                        let value = Encoding.UTF8.GetString(bytes).Trim()

                        if String.IsNullOrWhiteSpace(value) then
                            Ok None
                        else
                            Ok(Some value)
                finally
                    if pwdData <> IntPtr.Zero then
                        SecKeychainItemFreeContent(IntPtr.Zero, pwdData) |> ignore

                    if itemRef <> IntPtr.Zero then
                        CFRelease(itemRef)

            member _.Save(secret: string) =
                let trimmed = if isNull secret then "" else secret.Trim()

                if String.IsNullOrWhiteSpace(trimmed) then
                    Error "API Key 不能为空"
                else
                    let secretBytes = Encoding.UTF8.GetBytes(trimmed)
                    let mutable pwdLen = 0u
                    let mutable pwdData = IntPtr.Zero
                    let mutable itemRef = IntPtr.Zero

                    let findStatus =
                        SecKeychainFindGenericPassword(
                            IntPtr.Zero,
                            uint32 serviceBytes.Length,
                            serviceBytes,
                            uint32 accountBytes.Length,
                            accountBytes,
                            &pwdLen,
                            &pwdData,
                            &itemRef
                        )

                    try
                        if pwdData <> IntPtr.Zero then
                            SecKeychainItemFreeContent(IntPtr.Zero, pwdData) |> ignore

                        if findStatus = ErrSecSuccess && itemRef <> IntPtr.Zero then
                            let updateStatus =
                                SecKeychainItemModifyAttributesAndData(
                                    itemRef,
                                    IntPtr.Zero,
                                    uint32 secretBytes.Length,
                                    secretBytes
                                )

                            if updateStatus = ErrSecSuccess then
                                Ok()
                            else
                                Error $"macOS Keychain update failed (OSStatus {updateStatus})"
                        elif findStatus = ErrSecItemNotFound then
                            let addStatus =
                                SecKeychainAddGenericPassword(
                                    IntPtr.Zero,
                                    uint32 serviceBytes.Length,
                                    serviceBytes,
                                    uint32 accountBytes.Length,
                                    accountBytes,
                                    uint32 secretBytes.Length,
                                    secretBytes,
                                    IntPtr.Zero
                                )

                            if addStatus = ErrSecSuccess then
                                Ok()
                            else
                                Error $"macOS Keychain save failed (OSStatus {addStatus})"
                        else
                            Error $"macOS Keychain lookup failed (OSStatus {findStatus})"
                    finally
                        if itemRef <> IntPtr.Zero then
                            CFRelease(itemRef)

            member _.Clear() =
                let mutable pwdLen = 0u
                let mutable pwdData = IntPtr.Zero
                let mutable itemRef = IntPtr.Zero

                let findStatus =
                    SecKeychainFindGenericPassword(
                        IntPtr.Zero,
                        uint32 serviceBytes.Length,
                        serviceBytes,
                        uint32 accountBytes.Length,
                        accountBytes,
                        &pwdLen,
                        &pwdData,
                        &itemRef
                    )

                try
                    if pwdData <> IntPtr.Zero then
                        SecKeychainItemFreeContent(IntPtr.Zero, pwdData) |> ignore

                    if findStatus = ErrSecItemNotFound then
                        Ok()
                    elif findStatus = ErrSecSuccess && itemRef <> IntPtr.Zero then
                        let deleteStatus = SecKeychainItemDelete(itemRef)

                        if deleteStatus = ErrSecSuccess then
                            Ok()
                        else
                            Error $"macOS Keychain delete failed (OSStatus {deleteStatus})"
                    else
                        Error $"macOS Keychain lookup failed (OSStatus {findStatus})"
                finally
                    if itemRef <> IntPtr.Zero then
                        CFRelease(itemRef) }
#else
    let createDefault () : ISecretStore =
        { new ISecretStore with
            member _.Load() = Ok None

            member _.Save(_) =
                Error "Secure storage is unavailable on this platform"

            member _.Clear() = Ok() }
#endif
#endif
