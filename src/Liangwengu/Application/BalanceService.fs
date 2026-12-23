namespace Liangwengu.Application

open System
open System.Threading
open System.Threading.Tasks
open Liangwengu
open Liangwengu.Platform

/// 余额服务：负责 API Key 安全读写、本地余额缓存、单飞异步查询与 TTL 节流
type BalanceService
    (
        secretStore: ISecretStore,
        loadKeyOnOpen: bool,
        fetchBalance: string -> CancellationToken -> Task<Result<BalanceSnapshot, BalanceError>>,
        loadCache: string -> BalanceSnapshot option,
        saveCache: BalanceSnapshot -> unit,
        clearCache: unit -> unit,
        clock: unit -> DateTimeOffset,
        onStateChanged: BalanceViewState -> unit
    ) =

    static let staleThreshold = TimeSpan.FromMinutes 5.0
    let gate = obj ()
    let mutable activeKey: string option = None
    let mutable activeMask: string = ""
    let mutable activeFingerprint: string = ""
    let mutable lastSnapshot: BalanceSnapshot option = None
    let mutable state: BalanceViewState = AwaitingQuery
    let mutable requestVersion: int64 = 0L
    let mutable isFetching: bool = false
    let mutable activeCts: CancellationTokenSource option = None

    let setState next =
        state <- next
        onStateChanged next

    let cancelInFlightLocked () =
        match activeCts with
        | Some cts ->
            cts.Cancel()
            cts.Dispose()
            activeCts <- None
        | None -> ()

        isFetching <- false

    let refreshActiveKey force =
        let work =
            lock gate (fun () ->
                match activeKey with
                | None -> None
                | Some key ->
                    if isFetching then
                        None
                    else
                        let isFresh =
                            match lastSnapshot with
                            | Some snap -> (clock () - snap.FetchedAt) < staleThreshold
                            | None -> false

                        if not force && isFresh then
                            None
                        else
                            requestVersion <- requestVersion + 1L
                            let version = requestVersion
                            isFetching <- true
                            let cts = new CancellationTokenSource()
                            activeCts <- Some cts
                            let mask = activeMask
                            let cached = lastSnapshot
                            setState (Loading(mask, cached))
                            Some(version, key, mask, cached, cts))

        match work with
        | None -> ()
        | Some(version, key, mask, cached, cts) ->
            task {
                try
                    let! result = fetchBalance key cts.Token

                    lock gate (fun () ->
                        if version = requestVersion then
                            isFetching <- false
                            activeCts <- None

                            match result with
                            | Ok snap ->
                                lastSnapshot <- Some snap
                                saveCache snap
                                setState (Loaded(mask, snap))
                            | Error err -> setState (Failed(mask, err, cached)))
                finally
                    cts.Dispose()
            }
            |> ignore

    let loadSavedKey version =
        let result =
            try
                secretStore.Load()
            with _ ->
                Error "无法读取 API Key"

        // 授权期间可能已更换、清除密钥或退出应用。
        let shouldRefresh =
            lock gate (fun () ->
                if version <> requestVersion then
                    false
                else
                    match result with
                    | Ok(Some key) when not (String.IsNullOrWhiteSpace(key)) ->
                        let trimmed = key.Trim()
                        activeKey <- Some trimmed
                        activeMask <- BalanceTypes.maskApiKey trimmed
                        activeFingerprint <- BalanceTypes.keyFingerprint trimmed
                        lastSnapshot <- loadCache activeFingerprint
                        lastSnapshot |> Option.iter (fun snap -> setState (Loaded(activeMask, snap)))
                        true
                    | Ok _ ->
                        setState Unconfigured
                        false
                    | Error _ ->
                        setState KeyReadFailed
                        false)

        if shouldRefresh then
            refreshActiveKey false

    member _.CurrentState = lock gate (fun () -> state)

    member _.Refresh(force: bool) =
        let pendingLoad =
            lock gate (fun () ->
                let shouldLoad =
                    match state with
                    | AwaitingQuery -> force || loadKeyOnOpen
                    | KeyReadFailed -> force
                    | _ -> false

                if shouldLoad && activeKey.IsNone then
                    setState ReadingKey
                    Some requestVersion
                else
                    None)

        match pendingLoad with
        | None -> refreshActiveKey force
        // 等待钥匙串授权时不阻塞 UI，也不持有余额服务的锁。
        | Some version -> Task.Run(fun () -> loadSavedKey version) |> ignore

    member _.SaveKey(rawKey: string) : Result<unit, string> =
        let trimmed = if isNull rawKey then "" else rawKey.Trim()

        if String.IsNullOrWhiteSpace(trimmed) then
            Error "API Key 不能为空"
        else
            match secretStore.Save(trimmed) with
            | Error msg -> Error msg
            | Ok() ->
                let newMask = BalanceTypes.maskApiKey trimmed
                let newFp = BalanceTypes.keyFingerprint trimmed

                lock gate (fun () ->
                    cancelInFlightLocked ()
                    requestVersion <- requestVersion + 1L

                    if activeFingerprint <> newFp then
                        clearCache ()
                        lastSnapshot <- None

                    activeKey <- Some trimmed
                    activeMask <- newMask
                    activeFingerprint <- newFp)

                refreshActiveKey true
                Ok()

    member _.ClearKey() : Result<unit, string> =
        let clearResult = secretStore.Clear()
        clearCache ()

        lock gate (fun () ->
            cancelInFlightLocked ()
            requestVersion <- requestVersion + 1L
            activeKey <- None
            activeMask <- ""
            activeFingerprint <- ""
            lastSnapshot <- None
            setState Unconfigured)

        clearResult

    interface IDisposable with
        member _.Dispose() =
            lock gate (fun () ->
                requestVersion <- requestVersion + 1L
                activeKey <- None
                cancelInFlightLocked ())
