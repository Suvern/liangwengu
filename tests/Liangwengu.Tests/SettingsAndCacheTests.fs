module Liangwengu.Tests.SettingsAndCacheTests

open System
open System.IO
open Liangwengu
open Xunit

let private withTempDir (action: string -> unit) =
    let dir = Path.Combine(Path.GetTempPath(), $"lwg-test-{Guid.NewGuid():N}")
    Directory.CreateDirectory(dir) |> ignore

    try
        action dir
    finally
        if Directory.Exists(dir) then
            Directory.Delete(dir, recursive = true)

[<Fact>]
let ``SettingsStore 正常往返并在损坏时回退默认值`` () =
    withTempDir (fun dir ->
        let path = Path.Combine(dir, "settings.json")
        Assert.Equal(SettingsStore.defaults, SettingsStore.loadFrom path)

        let saved = { SwitchNotifyEnabled = true }
        Assert.Equal(Ok(), SettingsStore.saveTo path saved)
        Assert.Equal(saved, SettingsStore.loadFrom path)

        File.WriteAllText(path, "{not-valid-json")
        Assert.Equal(SettingsStore.defaults, SettingsStore.loadFrom path))

[<Fact>]
let ``BalanceCacheStore 仅在指纹匹配时返回缓存并在清除后失效`` () =
    withTempDir (fun dir ->
        let path = Path.Combine(dir, "balance-cache.json")
        let fp = BalanceTypes.keyFingerprint "sk-test-cache-1234"

        let snap: BalanceSnapshot =
            { IsAvailable = true
              Balances =
                [ { Currency = "CNY"
                    TotalBalance = 42.50m
                    GrantedBalance = 2.50m
                    ToppedUpBalance = 40.00m } ]
              FetchedAt = DateTimeOffset(2026, 8, 18, 5, 0, 0, TimeSpan.Zero)
              KeyFingerprint = fp }

        BalanceCacheStore.saveTo path snap
        Assert.Equal(Some snap, BalanceCacheStore.loadFrom path fp)
        Assert.True((BalanceCacheStore.loadFrom path "other-fp").IsNone)

        BalanceCacheStore.clearAt path
        Assert.True((BalanceCacheStore.loadFrom path fp).IsNone))

#if WIN32
[<Fact>]
let ``SecretStore Windows DPAPI 加密保存与读取往返`` () =
    withTempDir (fun dir ->
        let path = Path.Combine(dir, "balance-key.bin")
        let store = Liangwengu.Platform.SecretStore.createWindowsStore path
        let secret = "sk-dpapi-roundtrip-secret-9876"

        Assert.Equal(Ok None, store.Load())
        Assert.Equal(Ok(), store.Save(secret))

        // 文件应为密文而非明文
        let rawBytes = File.ReadAllBytes(path)
        let rawText = System.Text.Encoding.UTF8.GetString(rawBytes)
        Assert.DoesNotContain(secret, rawText)

        Assert.Equal(Ok(Some secret), store.Load())
        Assert.Equal(Ok(), store.Clear())
        Assert.Equal(Ok None, store.Load()))
#endif
