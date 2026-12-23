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
    let mutable state: BalanceViewState = Unconfigured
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

    member _.CurrentState = lock gate (fun () -> state)

    member _.Initialize() =
        match secretStore.Load() with
        | Ok(Some key) when not (String.IsNullOrWhiteSpace(key)) ->
            let trimmed = key.Trim()
            let mask = BalanceTypes.maskApiKey trimmed
            let fp = BalanceTypes.keyFingerprint trimmed
            let cached = loadCache fp

            lock gate (fun () ->
                activeKey <- Some trimmed
                activeMask <- mask
                activeFingerprint <- fp
                lastSnapshot <- cached

                match cached with
                | Some snap -> setState (Loaded(mask, snap))
                | None -> setState (Loading(mask, None)))
        | _ ->
            lock gate (fun () ->
                activeKey <- None
                activeMask <- ""
                activeFingerprint <- ""
                lastSnapshot <- None
                setState Unconfigured)

    member this.Refresh(force: bool) =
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

    member this.SaveKey(rawKey: string) : Result<unit, string> =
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

                this.Refresh(force = true)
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
            lock gate (fun () -> cancelInFlightLocked ())
