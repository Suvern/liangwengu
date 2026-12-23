namespace Liangwengu.Presentation

open System
open Avalonia
open Avalonia.Controls
open Avalonia.FuncUI.Hosts
open Avalonia.FuncUI.Types
open Avalonia.FuncUI.VirtualDom
open Avalonia.Input
open Avalonia.Media
open Avalonia.Styling
open Avalonia.Threading
open Liangwengu

/// 单例无边框托盘 Panel 窗口（支持失焦/Esc 自动隐藏与托盘二次点击防抖）
type PanelWindow(platformStyle: PanelPlatformStyle, actions: PanelActions) as this =
    inherit HostWindow()

    let mutable currentState: PanelState option = None
    let mutable localState = PanelUiLocalState.initial
    let mutable caretOffsetDip = 300.0
    let mutable lastAnchorRect: PixelRectI option = None
    let mutable lastClickPoint: PixelPointI option = None
    let mutable lastDeactivatedAt = DateTimeOffset.MinValue
    let mutable isShuttingDown = false
    let mutable lastView: IView option = None
    let mutable isRepositioning = false

    let isDarkTheme () =
        match Application.Current with
        | null -> false
        | app -> app.ActualThemeVariant = ThemeVariant.Dark

    let computeAndApplyPosition () =
        if not isRepositioning then
            let screens = this.Screens

            let targetScreenOpt =
                let probePoint =
                    match lastAnchorRect, lastClickPoint with
                    | Some r, _ -> Some(PixelPoint(r.X + r.Width / 2, r.Y + r.Height / 2))
                    | None, Some p -> Some(PixelPoint(p.X, p.Y))
                    | None, None -> None

                match probePoint with
                | Some pt ->
                    screens.All
                    |> Seq.tryFind (fun s -> s.Bounds.Contains(pt))
                    |> Option.orElse (Option.ofObj screens.Primary)
                | None -> Option.ofObj screens.Primary

            match targetScreenOpt with
            | None -> ()
            | Some screen ->
                let wa = screen.WorkingArea
                let maxH = float wa.Height / max 1.0 screen.Scaling * 0.85
                this.MaxHeight <- maxH

                let measuredH =
                    if this.Bounds.Height > 10.0 then
                        this.Bounds.Height
                    elif this.ClientSize.Height > 10.0 then
                        this.ClientSize.Height
                    else
                        540.0

                let estHeight = min maxH measuredH

                let preferredEdge =
                    match platformStyle with
                    | MacOSStyle -> PanelEdge.Top
                    | WindowsStyle -> PanelEdge.Bottom

                let placement =
                    PanelPlacement.compute
                        { PanelWidthDip = 360.0
                          PanelHeightDip = estHeight
                          GapDip = 12.0
                          MarginDip = 12.0
                          AnchorRect = lastAnchorRect
                          ClickPoint = lastClickPoint
                          PreferredEdge = preferredEdge
                          TargetScreen =
                            { WorkingArea =
                                { X = wa.X
                                  Y = wa.Y
                                  Width = wa.Width
                                  Height = wa.Height }
                              Scaling = screen.Scaling } }

                let nextPos = PixelPoint(placement.Position.X, placement.Position.Y)
                let caretChanged = abs (caretOffsetDip - placement.CaretCenterOffsetDip) > 0.5
                caretOffsetDip <- placement.CaretCenterOffsetDip

                if this.Position <> nextPos then
                    isRepositioning <- true

                    try
                        this.Position <- nextPos
                    finally
                        isRepositioning <- false

                if caretChanged && platformStyle = MacOSStyle then
                    this.Render()

    let scheduleReposition () =
        Dispatcher.UIThread.Post(
            (fun () ->
                if this.IsVisible then
                    computeAndApplyPosition ()),
            DispatcherPriority.Render
        )

    let wrappedActions =
        { actions with
            OnToggleAutostart =
                fun _ ->
                    let current =
                        match currentState with
                        | Some s -> s.AutostartEnabled
                        | None -> false

                    actions.OnToggleAutostart(not current)
            OnToggleSwitchNotify =
                fun _ ->
                    let current =
                        match currentState with
                        | Some s -> s.SwitchNotifyEnabled
                        | None -> false

                    actions.OnToggleSwitchNotify(not current)
            OnSaveApiKey = fun _ -> actions.OnSaveApiKey localState.ApiKeyDraft
            OnLocalStateChange =
                fun update ->
                    localState <- update localState
                    this.Render()
                    scheduleReposition () }

    do
        this.Width <- 360.0
        this.SizeToContent <- SizeToContent.Height
        this.CanResize <- false
        this.ShowInTaskbar <- false
        this.Topmost <- true
        this.WindowDecorations <- WindowDecorations.None
        this.Background <- Brushes.Transparent

        this.TransparencyLevelHint <-
            match platformStyle with
            // macOS 的窗口模糊覆盖整个矩形，会露在圆角和箭头外侧。
            | MacOSStyle -> [| WindowTransparencyLevel.Transparent |]
            | WindowsStyle ->
                [| WindowTransparencyLevel.AcrylicBlur
                   WindowTransparencyLevel.Blur
                   WindowTransparencyLevel.Transparent |]

        this.KeyDown.Add(fun e ->
            if e.Key = Key.Escape then
                this.Hide()
                e.Handled <- true)

        this.Deactivated.Add(fun _ ->
            if this.IsVisible then
                lastDeactivatedAt <- DateTimeOffset.UtcNow
                this.Hide())

        this.Closing.Add(fun e ->
            // Dock「退出」也会触发面板的 Closing，不能把应用退出当作收起面板。
            match e.CloseReason with
            | WindowCloseReason.ApplicationShutdown
            | WindowCloseReason.OSShutdown -> isShuttingDown <- true
            | _ when not isShuttingDown ->
                e.Cancel <- true
                this.Hide()
            | _ -> ())

        this.SizeChanged.Add(fun _ ->
            if this.IsVisible then
                computeAndApplyPosition ())

        this.Opened.Add(fun _ -> computeAndApplyPosition ())

        match Application.Current with
        | null -> ()
        | app -> app.ActualThemeVariantChanged.Add(fun _ -> this.Render())

    member _.Render() =
        match currentState with
        | None -> ()
        | Some state ->
            let nextView =
                PanelView.view platformStyle (isDarkTheme ()) caretOffsetDip state localState wrappedActions

            VirtualDom.updateRoot (this, lastView, Some nextView)
            lastView <- Some nextView

    member _.UpdateState(state: PanelState) =
        this.Title <- state.PersonaName
        currentState <- Some state
        this.Render()

    member _.ShouldIgnoreToggleClick() =
        (DateTimeOffset.UtcNow - lastDeactivatedAt).TotalMilliseconds < 220.0

    member _.ToggleAt(anchorRect: PixelRectI option, clickPoint: PixelPointI option) =
        if this.IsVisible then
            this.Hide()
        elif not (this.ShouldIgnoreToggleClick()) then
            this.PositionNear(anchorRect, clickPoint)
            this.Show()
            this.Activate()
            scheduleReposition ()

    member _.PositionNear(anchorRect: PixelRectI option, clickPoint: PixelPointI option) =
        lastAnchorRect <- anchorRect
        lastClickPoint <- clickPoint
        this.Render()
        computeAndApplyPosition ()

    member _.CloseForShutdown() =
        // 未展示过的面板不在 lifetime.Windows 中，需要在退出时主动关闭。
        if not isShuttingDown then
            isShuttingDown <- true
            this.Close()
