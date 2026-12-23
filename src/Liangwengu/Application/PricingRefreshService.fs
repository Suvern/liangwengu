namespace Liangwengu

open System
open System.Threading
open Avalonia.Threading

type PricingRefreshCallbacks =
    { OnRefreshingChanged: bool -> unit
      OnUpdated: PricingSnapshot * DateTimeOffset -> unit
      OnError: string option -> unit }

/// 定价刷新协调器：支持自动 30 分钟轮询、手动刷新、单飞防重入与资源释放
type PricingRefreshController(callbacks: PricingRefreshCallbacks) =
    let mutable refreshState = Application.PricingRefreshState.initial
    let mutable isRefreshing = 0
    let mutable disposed = false
    let timer = new DispatcherTimer()

    let postToUI (action: unit -> unit) =
        if not disposed then
            Dispatcher.UIThread.Post(fun () ->
                if not disposed then
                    try
                        action ()
                    with ex ->
                        Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Pricing UI callback failed: {ex.Message}"))

    let trigger (isManual: bool) =
        if not disposed && Interlocked.CompareExchange(&isRefreshing, 1, 0) = 0 then
            postToUI (fun () ->
                callbacks.OnRefreshingChanged true

                if isManual then
                    callbacks.OnError None)

            async {
                try
                    try
                        let! remote = PricingFetcher.tryFetchRemote ()

                        match remote with
                        | Some snap ->
                            refreshState <- Application.PricingRefreshState.succeeded ()
                            let fetchedAt = DateTimeOffset.UtcNow
                            PricingFetcher.saveLocalCache snap

                            postToUI (fun () ->
                                callbacks.OnError None
                                callbacks.OnUpdated(snap, fetchedAt))
                        | None ->
                            let message = "定价数据拉取失败，当前沿用本地数据"

                            if
                                not isManual
                                && System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()
                            then
                                let state, shouldNotify = Application.PricingRefreshState.failed refreshState
                                refreshState <- state

                                if shouldNotify then
                                    Platform.Notification.show "liangwengu" "pricing.json拉取失败，请确认您可以正常访问GitHub"
                                    |> ignore

                            postToUI (fun () -> callbacks.OnError(Some message))
                    with ex ->
                        Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Pricing refresh failed: {ex.Message}")
                        postToUI (fun () -> callbacks.OnError(Some "定价刷新异常"))
                finally
                    Interlocked.Exchange(&isRefreshing, 0) |> ignore
                    postToUI (fun () -> callbacks.OnRefreshingChanged false)
            }
            |> Async.Start

    do
        timer.Interval <- TimeSpan.FromMinutes 30.0
        timer.Tick.Add(fun _ -> trigger false)
        timer.Start()

    member _.RefreshNow() = trigger true
    member _.RefreshBackground() = trigger false

    interface IDisposable with
        member _.Dispose() =
            disposed <- true
            timer.Stop()

module PricingService =
    let start (onUpdate: PricingSnapshot -> unit) : IDisposable =
        new PricingRefreshController(
            { OnRefreshingChanged = fun _ -> ()
              OnUpdated = fun (snap, _) -> onUpdate snap
              OnError = fun _ -> () }
        )
        :> IDisposable
