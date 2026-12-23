namespace Liangwengu.Presentation

open System
open System.Diagnostics
open Avalonia
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.Threading
open Liangwengu
open Liangwengu.Application
open Liangwengu.Platform

module TrayApplication =

    let private openOfficialPricing () =
        try
            Process.Start(
                ProcessStartInfo(
                    FileName = "https://api-docs.deepseek.com/zh-cn/quick_start/pricing/",
                    UseShellExecute = true
                )
            )
            |> ignore
        with ex ->
            Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Failed to open pricing URL: {ex.Message}")

    let private currentPlatformStyle () =
        if OperatingSystem.IsMacOS() then
            MacOSStyle
        else
            WindowsStyle

    let private safeAutostartEnabled () =
        try
            Autostart.isEnabled ()
        with _ ->
            false

    let start (app: Application) (lifetime: IClassicDesktopStyleApplicationLifetime) =
        let initialSnap, initialSource, initialSyncAt =
            PricingFetcher.loadInitialWithMeta ()

        let mutable activeSnapshot = initialSnap
        let mutable activeSource = initialSource
        let mutable lastSyncAt = initialSyncAt
        let mutable isRefreshingPricing = false
        let mutable pricingError: string option = None
        let mutable settings = SettingsStore.load ()
        let mutable autostartEnabled = safeAutostartEnabled ()
        let loadKeyOnOpen = not (OperatingSystem.IsMacOS())
        let mutable balanceViewState = if loadKeyOnOpen then ReadingKey else AwaitingQuery
        let mutable lastShownPeriod: Period option = None
        let mutable lastRenderedMinute: (DateTime * int * int) option = None

        let initialPeriod = Domain.periodOf activeSnapshot.PeakPolicy DateTimeOffset.UtcNow
        let mutable notifierState = SwitchNotifier.syncWithoutNotify initialPeriod

        let trayHost = TrayHost.create app lifetime.Shutdown
        let secretStore = SecretStore.createDefault ()

        let mutable panelWindowOpt: PanelWindow option = None
        let mutable refreshControllerOpt: PricingRefreshController option = None

        let buildState (now: DateTimeOffset) =
            PanelState.build
                activeSnapshot
                now
                activeSource
                lastSyncAt
                isRefreshingPricing
                pricingError
                balanceViewState
                autostartEnabled
                settings.SwitchNotifyEnabled

        let updateTrayAndPanel (now: DateTimeOffset) (fromClockTick: bool) =
            let period = Domain.periodOf activeSnapshot.PeakPolicy now

            if lastShownPeriod <> Some period then
                trayHost.UpdatePeriod period
                lastShownPeriod <- Some period

            match Domain.nextSwitch activeSnapshot.PeakPolicy now with
            | Some(_, switchAt) -> trayHost.UpdateTooltip(Domain.tooltip period (switchAt - now) activeSnapshot.Models)
            | None -> trayHost.UpdateTooltip(Domain.tooltipWithoutSwitch period activeSnapshot.Models)

            if fromClockTick then
                let nextNotifier, maybeNotice =
                    SwitchNotifier.evaluate settings.SwitchNotifyEnabled activeSnapshot period notifierState

                notifierState <- nextNotifier

                match maybeNotice with
                | Some(title, body) -> Notification.show title body |> ignore
                | None -> ()

            panelWindowOpt |> Option.iter (fun w -> w.UpdateState(buildState now))

        let balanceService =
            new BalanceService(
                secretStore,
                loadKeyOnOpen,
                BalanceClient.fetch,
                BalanceCacheStore.load,
                BalanceCacheStore.save,
                BalanceCacheStore.clear,
                (fun () -> DateTimeOffset.UtcNow),
                (fun nextBalance ->
                    Dispatcher.UIThread.Post(fun () ->
                        balanceViewState <- nextBalance
                        updateTrayAndPanel DateTimeOffset.UtcNow false))
            )

        let actions: PanelActions =
            { OnRefreshPricing = fun () -> refreshControllerOpt |> Option.iter (fun c -> c.RefreshNow())
              OnRefreshBalance = fun () -> balanceService.Refresh(force = true)
              OnSaveApiKey = fun key -> balanceService.SaveKey(key)
              OnClearApiKey = fun () -> balanceService.ClearKey() |> ignore
              OnToggleAutostart =
                fun enabled ->
                    async {
                        try
                            if enabled then
                                Autostart.enable ()
                            else
                                Autostart.disable ()
                        with ex ->
                            Console.Error.WriteLine($"Autostart operation failed: {ex.Message}")

                        let actual = safeAutostartEnabled ()

                        Dispatcher.UIThread.Post(fun () ->
                            autostartEnabled <- actual
                            updateTrayAndPanel DateTimeOffset.UtcNow false)
                    }
                    |> Async.Start
              OnToggleSwitchNotify =
                fun enabled ->
                    let next =
                        { settings with
                            SwitchNotifyEnabled = enabled }

                    settings <- next
                    SettingsStore.save next |> ignore
                    updateTrayAndPanel DateTimeOffset.UtcNow false
              OnOpenOfficialPricing = openOfficialPricing
              OnQuit = lifetime.Shutdown
              OnLocalStateChange = ignore }

        let panelWindow = new PanelWindow(currentPlatformStyle (), actions)
        panelWindowOpt <- Some panelWindow

        let refreshController =
            new PricingRefreshController(
                { OnRefreshingChanged =
                    fun busy ->
                        isRefreshingPricing <- busy
                        updateTrayAndPanel DateTimeOffset.UtcNow false
                  OnUpdated =
                    fun (snap, fetchedAt) ->
                        let now = DateTimeOffset.UtcNow
                        activeSnapshot <- snap
                        activeSource <- Remote
                        lastSyncAt <- Some fetchedAt
                        pricingError <- None

                        notifierState <-
                            SwitchNotifier.syncWithoutNotify (Domain.periodOf activeSnapshot.PeakPolicy now)

                        updateTrayAndPanel now false
                  OnError =
                    fun err ->
                        pricingError <- err
                        updateTrayAndPanel DateTimeOffset.UtcNow false }
            )

        refreshControllerOpt <- Some refreshController

        trayHost.OnActivate(fun args ->
            let now = DateTimeOffset.UtcNow
            updateTrayAndPanel now false
            panelWindow.ToggleAt(args.AnchorRect, args.ClickPoint)

            if panelWindow.IsVisible then
                balanceService.Refresh(force = false))

        let timer = DispatcherTimer()
        timer.Interval <- TimeSpan.FromSeconds 1.0

        timer.Tick.Add(fun _ ->
            let now = DateTimeOffset.UtcNow
            let minuteKey = (now.Date, now.Hour, now.Minute)

            if lastRenderedMinute <> Some minuteKey then
                lastRenderedMinute <- Some minuteKey
                updateTrayAndPanel now true)

        timer.Start()

        updateTrayAndPanel DateTimeOffset.UtcNow false
        refreshController.RefreshBackground()

        lifetime.Exit.Add(fun _ ->
            timer.Stop()
            (refreshController :> IDisposable).Dispose()
            (balanceService :> IDisposable).Dispose()
            trayHost.Dispose()
            panelWindow.CloseForShutdown())

        let platform =
            if OperatingSystem.IsMacOS() then
                "macOS"
            else
                Environment.OSVersion.Platform.ToString()

        Console.Error.WriteLine($"[{DateTimeOffset.Now:O}] Liangwengu 0.4.0 Panel initialized on {platform}")
