namespace Liangwengu

open System
open System.IO
open System.Text.Json
open System.Text.Json.Serialization

/// 余额本地缓存（不含 API Key 明文，仅保存指纹用于校验归属）
module BalanceCacheStore =

    let private jsonOptions =
        let o =
            JsonSerializerOptions(PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true)

        o.Converters.Add(JsonFSharpConverter())
        o

    let defaultPath () : string =
        let appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
        Path.Combine(appData, "liangwengu", "balance-cache.json")

    let loadFrom (path: string) (expectedFingerprint: string) : BalanceSnapshot option =
        try
            if String.IsNullOrWhiteSpace(expectedFingerprint) || not (File.Exists(path)) then
                None
            else
                let json = File.ReadAllText(path)
                let snap = JsonSerializer.Deserialize<BalanceSnapshot>(json, jsonOptions)

                if obj.ReferenceEquals(snap, null) || snap.KeyFingerprint <> expectedFingerprint then
                    None
                else
                    Some snap
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Loading balance cache failed: {ex.Message}")
            None

    let saveTo (path: string) (snapshot: BalanceSnapshot) : unit =
        try
            let dir = Path.GetDirectoryName(path)

            if not (String.IsNullOrEmpty(dir)) && not (Directory.Exists(dir)) then
                Directory.CreateDirectory(dir) |> ignore

            let tempPath = $"{path}.tmp"
            let json = JsonSerializer.Serialize(snapshot, jsonOptions)
            File.WriteAllText(tempPath, json)
            File.Move(tempPath, path, overwrite = true)
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Saving balance cache failed: {ex.Message}")

    let clearAt (path: string) : unit =
        try
            if File.Exists(path) then
                File.Delete(path)
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Clearing balance cache failed: {ex.Message}")

    let load expectedFingerprint =
        loadFrom (defaultPath ()) expectedFingerprint

    let save snapshot = saveTo (defaultPath ()) snapshot
    let clear () = clearAt (defaultPath ())
