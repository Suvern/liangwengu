namespace Liangwengu.Presentation

open System
open System.Runtime.InteropServices
open Avalonia
open Avalonia.Controls
open Avalonia.Platform
open Liangwengu

type TrayActivateArgs =
    { AnchorRect: PixelRectI option
      ClickPoint: PixelPointI option }

type ITrayHost =
    inherit IDisposable
    abstract OnActivate: (TrayActivateArgs -> unit) -> unit
    abstract UpdatePeriod: Period -> unit
    abstract UpdateTooltip: string -> unit

module TrayHost =

#if WIN32
    [<Struct; StructLayout(LayoutKind.Sequential)>]
    type private WinPoint =
        val mutable X: int
        val mutable Y: int

    [<DllImport("user32.dll")>]
    extern bool private GetCursorPos(WinPoint& lpPoint)

    let private tryGetCursorPoint () =
        let mutable pt = WinPoint()

        if GetCursorPos(&pt) then
            Some { X = pt.X; Y = pt.Y }
        else
            None

    let create (app: Application) (onExit: unit -> unit) : ITrayHost =
        let loadIcon name =
            use stream = AssetLoader.Open(Uri($"avares://liangwengu/Assets/{name}"))
            WindowIcon(stream)

        let peakIcon = loadIcon "peak.png"
        let valleyIcon = loadIcon "valley.png"
        let icon = new TrayIcon()
        icon.Icon <- valleyIcon
        let mutable handler: TrayActivateArgs -> unit = ignore

        let activate () =
            handler
                { AnchorRect = None
                  ClickPoint = tryGetCursorPoint () }

        icon.Clicked.Add(fun _ -> activate ())

        // 右键菜单提供最小兜底入口（展开面板 / 退出），左键直接展开/收起 Panel
        let menu = NativeMenu()
        let openItem = NativeMenuItem(Header = "打开面板")
        openItem.Click.Add(fun _ -> activate ())
        let exitItem = NativeMenuItem(Header = "退出")
        exitItem.Click.Add(fun _ -> onExit ())
        menu.Add openItem
        menu.Add(NativeMenuItemSeparator())
        menu.Add exitItem
        icon.Menu <- menu

        let icons = TrayIcons()
        icons.Add icon
        TrayIcon.SetIcons(app, icons)

        { new ITrayHost with
            member _.OnActivate(cb) = handler <- cb

            member _.UpdatePeriod(period) =
                icon.Icon <-
                    match period with
                    | Peak -> peakIcon
                    | OffPeak -> valleyIcon

            member _.UpdateTooltip(text) = icon.ToolTipText <- text

            member _.Dispose() =
                TrayIcon.SetIcons(app, TrayIcons())
                icon.Dispose() }
#else
#if MACOS
    open AppKit
    open Foundation

    [<Register("LiangwenguTrayTarget")>]
    type private TrayTarget(onClick: unit -> unit) =
        inherit NSObject()

        [<Export("handleClick:")>]
        member _.HandleClick(_sender: NSObject) = onClick ()

    let mutable private nsAppInitialized = false

    let private ensureNsApplicationInitialized () =
        if not nsAppInitialized then
            NSApplication.Init()
            nsAppInitialized <- true

    let create (_app: Application) (_onExit: unit -> unit) : ITrayHost =
        ensureNsApplicationInitialized ()

        let loadNsImage (name: string) =
            use stream = AssetLoader.Open(Uri($"avares://liangwengu/Assets/{name}"))
            use ms = new IO.MemoryStream()
            stream.CopyTo(ms)
            let bytes = ms.ToArray()
            use data = NSData.FromArray(bytes)
            let img = new NSImage(data)
            img.Size <- CoreGraphics.CGSize(18.0, 18.0)
            img.Template <- false
            img

        let peakImg = loadNsImage "peak.png"
        let valleyImg = loadNsImage "valley.png"

        let statusItem =
            NSStatusBar.SystemStatusBar.CreateStatusItem(NSStatusItemLength.Square)

        let mutable handler: TrayActivateArgs -> unit = ignore

        let getActivationArgs () =
            let btn = statusItem.Button
            let screens = NSScreen.Screens

            match Array.tryHead screens with
            | None -> { AnchorRect = None; ClickPoint = None }
            | Some primary ->
                let primaryHeight = float primary.Frame.Height

                let anchor =
                    if isNull btn || isNull btn.Window then
                        None
                    else
                        // Bounds 属于按钮自身，先转换到窗口坐标，保留状态栏按钮的内偏移。
                        let rect = btn.Window.ConvertRectToScreen(btn.ConvertRectToView(btn.Bounds, null))

                        if screens |> Array.exists (fun s -> s.Frame.Contains(rect)) then
                            Some(
                                PanelPlacement.fromAppKitRect
                                    primaryHeight
                                    (float rect.X)
                                    (float rect.Y)
                                    (float rect.Width)
                                    (float rect.Height)
                            )
                        else
                            None

                match anchor with
                | Some _ ->
                    { AnchorRect = anchor
                      ClickPoint = None }
                | None ->
                    // Bartender 等工具可能把原生按钮移到屏幕外，此时跟随实际点击位置。
                    let mouse = NSEvent.CurrentMouseLocation

                    { AnchorRect = None
                      ClickPoint =
                        Some
                            { X = int (Math.Round(float mouse.X))
                              Y = int (Math.Round(primaryHeight - float mouse.Y)) } }

        let target = new TrayTarget(fun () -> handler (getActivationArgs ()))

        if not (isNull statusItem.Button) then
            statusItem.Button.Image <- valleyImg
            statusItem.Button.Target <- target
            statusItem.Button.Action <- ObjCRuntime.Selector("handleClick:")

            // dotnet/macios binds sendActionOn: as NSEventType, though AppKit expects an NSEventMask bitmask.
            statusItem.Button.SendActionOn(
                LanguagePrimitives.EnumOfValue<uint64, NSEventType>(
                    uint64 (NSEventMask.LeftMouseUp ||| NSEventMask.RightMouseUp)
                )
            )
            |> ignore

        { new ITrayHost with
            member _.OnActivate(cb) = handler <- cb

            member _.UpdatePeriod(period) =
                if not (isNull statusItem.Button) then
                    statusItem.Button.Image <-
                        match period with
                        | Peak -> peakImg
                        | OffPeak -> valleyImg

            member _.UpdateTooltip(text) =
                if not (isNull statusItem.Button) then
                    statusItem.Button.ToolTip <- text

            member _.Dispose() =
                NSStatusBar.SystemStatusBar.RemoveStatusItem(statusItem)
                statusItem.Dispose()
                target.Dispose() }
#else
    let create (app: Application) (_onExit: unit -> unit) : ITrayHost =
        let loadIcon name =
            use stream = AssetLoader.Open(Uri($"avares://liangwengu/Assets/{name}"))
            WindowIcon(stream)

        let peakIcon = loadIcon "peak.png"
        let valleyIcon = loadIcon "valley.png"
        let icon = new TrayIcon()
        icon.Icon <- valleyIcon
        let mutable handler: TrayActivateArgs -> unit = ignore
        icon.Clicked.Add(fun _ -> handler { AnchorRect = None; ClickPoint = None })
        let icons = TrayIcons()
        icons.Add icon
        TrayIcon.SetIcons(app, icons)

        { new ITrayHost with
            member _.OnActivate(cb) = handler <- cb

            member _.UpdatePeriod(period) =
                icon.Icon <-
                    match period with
                    | Peak -> peakIcon
                    | OffPeak -> valleyIcon

            member _.UpdateTooltip(text) = icon.ToolTipText <- text

            member _.Dispose() =
                TrayIcon.SetIcons(app, TrayIcons())
                icon.Dispose() }
#endif
#endif
