module Liangwengu.Tests.BalanceServiceTests

open System
open System.Threading
open System.Threading.Tasks
open Liangwengu
open Liangwengu.Application
open Liangwengu.Platform
open Xunit

let private now = DateTimeOffset.UtcNow

let private snapshot fp =
    { IsAvailable = true
      Balances = []
      FetchedAt = now
      KeyFingerprint = fp }

let private createService autoLoad load cache =
    let mutable reads = 0
    let mutable queries = 0

    let store =
        { new ISecretStore with
            member _.Load() = load (Interlocked.Increment(&reads))
            member _.Save _ = Ok()
            member _.Clear() = Ok() }

    let fetch key _ =
        Interlocked.Increment(&queries) |> ignore
        Task.FromResult(Ok(snapshot (BalanceTypes.keyFingerprint key)))

    let service =
        new BalanceService(store, autoLoad, fetch, cache, ignore, ignore, (fun () -> now), ignore)

    service, (fun () -> Volatile.Read(&reads), Volatile.Read(&queries))

let private waitFor (service: BalanceService) predicate =
    Assert.True(SpinWait.SpinUntil((fun () -> predicate service.CurrentState), TimeSpan.FromSeconds 5.0))

let private loaded =
    function
    | Loaded _ -> true
    | _ -> false

[<Fact>]
let ``macOS 打开面板不读钥匙串，首次查询只读一次，后续刷新复用密钥`` () =
    use release = new ManualResetEventSlim(false)

    let load _ =
        release.Wait(TimeSpan.FromSeconds 5.0) |> ignore
        Ok(Some "fixture")

    let service, counts = createService false load (fun _ -> None)
    use service = service
    service.Refresh(false)
    service.Refresh(false)
    Assert.Equal(AwaitingQuery, service.CurrentState)
    Assert.Equal((0, 0), counts ())

    service.Refresh(true)
    service.Refresh(true)
    service.Refresh(false)
    Assert.Equal(ReadingKey, service.CurrentState)
    release.Set()
    waitFor service loaded
    service.Refresh(false)
    Assert.Equal((1, 1), counts ())
    service.Refresh(true)
    waitFor service loaded
    Assert.Equal((1, 2), counts ())

[<Fact>]
let ``拒绝授权后只允许手动重试，未保存密钥时展示输入框`` () =
    let load attempt =
        if attempt = 1 then Error "denied" else Ok None

    let service, counts = createService false load (fun _ -> None)
    use service = service
    service.Refresh(true)
    waitFor service ((=) KeyReadFailed)
    service.Refresh(false)
    Assert.Equal(KeyReadFailed, service.CurrentState)
    service.Refresh(true)
    waitFor service ((=) Unconfigured)
    Assert.Equal((2, 0), counts ())

    Assert.True(service.SaveKey("fixture") |> Result.isOk)
    waitFor service loaded
    Assert.True(service.ClearKey() |> Result.isOk)
    service.Refresh(false)
    Assert.Equal(Unconfigured, service.CurrentState)
    Assert.Equal((2, 1), counts ())

[<Theory>]
[<InlineData(false)>]
[<InlineData(true)>]
let ``首次读取后优先展示有效缓存`` (autoLoad: bool) =
    let service, counts =
        createService autoLoad (fun _ -> Ok(Some "fixture")) (snapshot >> Some)

    use service = service
    service.Refresh(not autoLoad)
    waitFor service loaded
    Assert.Equal((1, 0), counts ())
