namespace Liangwengu.Presentation

open System
open Avalonia
open Avalonia.Controls
open Avalonia.Controls.Primitives
open Avalonia.Controls.Shapes
open Avalonia.FuncUI.DSL
open Avalonia.FuncUI.Types
open Avalonia.Input
open Avalonia.Layout
open Avalonia.Media
open Avalonia.Media.Imaging
open Avalonia.Platform
open Liangwengu

type PanelPlatformStyle =
    | MacOSStyle
    | WindowsStyle

type PanelUiLocalState =
    { RulesExpanded: bool
      EditingApiKey: bool
      ApiKeyDraft: string
      ApiKeyLocalError: string option }

module PanelUiLocalState =
    let initial =
        { RulesExpanded = false
          EditingApiKey = false
          ApiKeyDraft = ""
          ApiKeyLocalError = None }

type PanelActions =
    { OnRefreshPricing: unit -> unit
      OnRefreshBalance: unit -> unit
      OnSaveApiKey: string -> Result<unit, string>
      OnClearApiKey: unit -> unit
      OnToggleAutostart: bool -> unit
      OnToggleSwitchNotify: bool -> unit
      OnOpenOfficialPricing: unit -> unit
      OnQuit: unit -> unit
      OnLocalStateChange: (PanelUiLocalState -> PanelUiLocalState) -> unit }

type private PanelPalette =
    { ShellBg: IBrush
      CardBg: IBrush
      SubtleBg: IBrush
      Border: IBrush
      Divider: IBrush
      Text: IBrush
      Text2: IBrush
      Text3: IBrush
      Accent: IBrush
      AccentBg: IBrush
      AccentBorder: IBrush
      AccentText: IBrush
      BadgeText: IBrush
      TrackBg: IBrush
      Brand: IBrush
      RulerBase: IBrush
      RulerPeak: IBrush
      RulerNow: IBrush
      OkBg: IBrush
      OkText: IBrush
      ErrBg: IBrush
      ErrBorder: IBrush
      ErrText: IBrush
      DangerText: IBrush
      SwitchOff: IBrush }

module PanelView =

    let private brush (hex: string) : IBrush = SolidColorBrush(Color.Parse(hex))
    /// 几乎不可见但能保证 Win32 分层窗口命中测试的画刷
    let private hitBrush: IBrush = brush "#01000000"

    let private palette (isDark: bool) (period: Period) : PanelPalette =
        match isDark, period with
        | false, OffPeak ->
            { ShellBg = brush "#F2FFFFFF"
              CardBg = brush "#FFFFFFFF"
              SubtleBg = brush "#FFF4F5F7"
              Border = brush "#170F172A"
              Divider = brush "#110F172A"
              Text = brush "#FF111827"
              Text2 = brush "#FF4B5563"
              Text3 = brush "#FF6B7280"
              Accent = brush "#FF10B981"
              AccentBg = brush "#1A10B981"
              AccentBorder = brush "#3D10B981"
              AccentText = brush "#FF047857"
              BadgeText = brush "#FFFFFFFF"
              TrackBg = brush "#140F172A"
              Brand = brush "#FF2563EB"
              RulerBase = brush "#3D10B981"
              RulerPeak = brush "#B8D97706"
              RulerNow = brush "#FF111827"
              OkBg = brush "#1F10B981"
              OkText = brush "#FF059669"
              ErrBg = brush "#17EF4444"
              ErrBorder = brush "#38EF4444"
              ErrText = brush "#FFB91C1C"
              DangerText = brush "#FFDC2626"
              SwitchOff = brush "#5964748B" }
        | false, Peak ->
            { ShellBg = brush "#F2FFFFFF"
              CardBg = brush "#FFFFFFFF"
              SubtleBg = brush "#FFF4F5F7"
              Border = brush "#170F172A"
              Divider = brush "#110F172A"
              Text = brush "#FF111827"
              Text2 = brush "#FF4B5563"
              Text3 = brush "#FF6B7280"
              Accent = brush "#FFD97706"
              AccentBg = brush "#1CF59E0B"
              AccentBorder = brush "#40D97706"
              AccentText = brush "#FFB45309"
              BadgeText = brush "#FFFFFFFF"
              TrackBg = brush "#140F172A"
              Brand = brush "#FF2563EB"
              RulerBase = brush "#3D10B981"
              RulerPeak = brush "#B8D97706"
              RulerNow = brush "#FF111827"
              OkBg = brush "#1F10B981"
              OkText = brush "#FF059669"
              ErrBg = brush "#17EF4444"
              ErrBorder = brush "#38EF4444"
              ErrText = brush "#FFB91C1C"
              DangerText = brush "#FFDC2626"
              SwitchOff = brush "#5964748B" }
        | true, OffPeak ->
            { ShellBg = brush "#EB1E2026"
              CardBg = brush "#0CFFFFFF"
              SubtleBg = brush "#10FFFFFF"
              Border = brush "#1CFFFFFF"
              Divider = brush "#14FFFFFF"
              Text = brush "#FFF3F4F6"
              Text2 = brush "#FFCBD5E1"
              Text3 = brush "#FF94A3B8"
              Accent = brush "#FF34D399"
              AccentBg = brush "#2134D399"
              AccentBorder = brush "#4234D399"
              AccentText = brush "#FF6EE7B7"
              BadgeText = brush "#FF0B1117"
              TrackBg = brush "#1FFFFFFF"
              Brand = brush "#FF3B82F6"
              RulerBase = brush "#3834D399"
              RulerPeak = brush "#BFFBBF24"
              RulerNow = brush "#FFF3F4F6"
              OkBg = brush "#2410B981"
              OkText = brush "#FF6EE7B7"
              ErrBg = brush "#24EF4444"
              ErrBorder = brush "#47EF4444"
              ErrText = brush "#FFFCA5A5"
              DangerText = brush "#FFF87171"
              SwitchOff = brush "#5994A3B8" }
        | true, Peak ->
            { ShellBg = brush "#EB1E2026"
              CardBg = brush "#0CFFFFFF"
              SubtleBg = brush "#10FFFFFF"
              Border = brush "#1CFFFFFF"
              Divider = brush "#14FFFFFF"
              Text = brush "#FFF3F4F6"
              Text2 = brush "#FFCBD5E1"
              Text3 = brush "#FF94A3B8"
              Accent = brush "#FFFBBF24"
              AccentBg = brush "#21FBBF24"
              AccentBorder = brush "#47FBBF24"
              AccentText = brush "#FFFCD34D"
              BadgeText = brush "#FF0B1117"
              TrackBg = brush "#1FFFFFFF"
              Brand = brush "#FF3B82F6"
              RulerBase = brush "#3834D399"
              RulerPeak = brush "#BFFBBF24"
              RulerNow = brush "#FFF3F4F6"
              OkBg = brush "#2410B981"
              OkText = brush "#FF6EE7B7"
              ErrBg = brush "#24EF4444"
              ErrBorder = brush "#47EF4444"
              ErrText = brush "#FFFCA5A5"
              DangerText = brush "#FFF87171"
              SwitchOff = brush "#5994A3B8" }

    let private loadBitmap (name: string) =
        lazy
            (use stream = AssetLoader.Open(Uri($"avares://liangwengu/Assets/{name}"))
             new Bitmap(stream))

    let private peakBitmap = loadBitmap "peak.png"
    let private valleyBitmap = loadBitmap "valley.png"

    let private monoFont =
        FontFamily("SF Mono, Menlo, Consolas, Cascadia Mono, monospace")

    let private refreshIconButton
        (p: PanelPalette)
        (size: float)
        (tooltipText: string)
        (disabled: bool)
        (onClick: unit -> unit)
        : IView =
        Button.create
            [ Button.width size
              Button.height size
              Button.minWidth 0.0
              Button.minHeight 0.0
              Button.padding 0.0
              Button.background hitBrush
              Button.borderThickness 0.0
              Button.cornerRadius 7.0
              Button.cursor (new Input.Cursor(Input.StandardCursorType.Hand))
              Button.isEnabled (not disabled)
              Button.horizontalContentAlignment HorizontalAlignment.Center
              Button.verticalContentAlignment VerticalAlignment.Center
              ToolTip.tip tooltipText
              Button.onClick ((fun _ -> onClick ()), SubPatchOptions.Always)
              Button.content (
                  Viewbox.create
                      [ Viewbox.width (size * 0.54)
                        Viewbox.height (size * 0.54)
                        Viewbox.isHitTestVisible false
                        Viewbox.child (
                            Path.create
                                [ Path.data "M21 12a9 9 0 1 1-2.64-6.36 M21 3 L21 9 L15 9"
                                  Path.stroke (if disabled then p.Text3 else p.Text2)
                                  Path.strokeThickness 2.0
                                  Path.strokeLineCap PenLineCap.Round
                                  Path.strokeJoin PenLineJoin.Round
                                  Path.isHitTestVisible false ]
                        ) ]
              ) ]

    let private pillToggle
        (p: PanelPalette)
        (labelText: string)
        (isOn: bool)
        (cardRadius: float)
        (onToggle: bool -> unit)
        : IView =
        Button.create
            [ Button.minWidth 0.0
              Button.minHeight 0.0
              Button.padding (Thickness(10.0, 7.0))
              Button.background p.CardBg
              Button.borderBrush p.Border
              Button.borderThickness 1.0
              Button.cornerRadius cardRadius
              Button.cursor (new Input.Cursor(Input.StandardCursorType.Hand))
              Button.horizontalAlignment HorizontalAlignment.Stretch
              Button.horizontalContentAlignment HorizontalAlignment.Stretch
              Button.onClick ((fun _ -> onToggle (not isOn)), SubPatchOptions.Always)
              Button.content (
                  DockPanel.create
                      [ DockPanel.lastChildFill true
                        DockPanel.isHitTestVisible false
                        DockPanel.children
                            [ Border.create
                                  [ DockPanel.dock Dock.Right
                                    Border.width 30.0
                                    Border.height 17.0
                                    Border.cornerRadius 99.0
                                    Border.background (if isOn then p.Brand else p.SwitchOff)
                                    Border.padding 2.0
                                    Border.verticalAlignment VerticalAlignment.Center
                                    Border.isHitTestVisible false
                                    Border.child (
                                        Ellipse.create
                                            [ Ellipse.width 13.0
                                              Ellipse.height 13.0
                                              Ellipse.fill Brushes.White
                                              Ellipse.isHitTestVisible false
                                              Ellipse.horizontalAlignment (
                                                  if isOn then
                                                      HorizontalAlignment.Right
                                                  else
                                                      HorizontalAlignment.Left
                                              ) ]
                                    ) ]
                              TextBlock.create
                                  [ TextBlock.text labelText
                                    TextBlock.fontSize 11.5
                                    TextBlock.fontWeight FontWeight.Medium
                                    TextBlock.foreground p.Text
                                    TextBlock.verticalAlignment VerticalAlignment.Center
                                    TextBlock.isHitTestVisible false ] ] ]
              ) ]

    let private renderHeader (p: PanelPalette) (state: PanelState) (actions: PanelActions) : IView =
        DockPanel.create
            [ DockPanel.margin (Thickness(2.0, 0.0, 2.0, 0.0))
              DockPanel.children
                  [ refreshIconButton p 26.0 "手动刷新价格" state.IsRefreshingPricing actions.OnRefreshPricing
                    |> fun v -> Border.create [ DockPanel.dock Dock.Right; Border.child v ]
                    StackPanel.create
                        [ StackPanel.orientation Orientation.Horizontal
                          StackPanel.spacing 7.0
                          StackPanel.verticalAlignment VerticalAlignment.Center
                          StackPanel.children
                              [ Ellipse.create
                                    [ Ellipse.width 8.0
                                      Ellipse.height 8.0
                                      Ellipse.fill p.Accent
                                      Ellipse.verticalAlignment VerticalAlignment.Center ]
                                TextBlock.create
                                    [ TextBlock.text "梁文谷"
                                      TextBlock.fontSize 12.5
                                      TextBlock.fontWeight FontWeight.SemiBold
                                      TextBlock.foreground p.Text
                                      TextBlock.verticalAlignment VerticalAlignment.Center ]
                                Border.create
                                    [ Border.background p.SubtleBg
                                      Border.cornerRadius 99.0
                                      Border.padding (Thickness(6.0, 1.5))
                                      Border.verticalAlignment VerticalAlignment.Center
                                      Border.child (
                                          TextBlock.create
                                              [ TextBlock.text "DeepSeek 定价"
                                                TextBlock.fontSize 10.5
                                                TextBlock.fontWeight FontWeight.Medium
                                                TextBlock.foreground p.Text3 ]
                                      ) ] ] ] ] ]

    let private renderProgressBar (p: PanelPalette) (progress: SegmentProgress option) : IView =
        let ratio, startLabel, midLabel, endLabel =
            match progress with
            | Some pr -> pr.ElapsedRatio, pr.StartLabel, $"已过 {pr.ElapsedPercent}%%", pr.EndLabel
            | None -> 0.0, "--", "--", "--"

        // Track width inside hero: 360 - 2*13 (shell pad) - 2*12 (hero pad) - 2 (borders) = 308 DIP
        let trackWidth = 308.0
        let fillWidth = max 0.0 (min trackWidth (trackWidth * ratio))

        StackPanel.create
            [ StackPanel.spacing 5.0
              StackPanel.children
                  [ Grid.create
                        [ Grid.height 7.0
                          Grid.children
                              [ Border.create
                                    [ Border.height 7.0
                                      Border.cornerRadius 99.0
                                      Border.background p.TrackBg
                                      Border.horizontalAlignment HorizontalAlignment.Stretch ]
                                Border.create
                                    [ Border.height 7.0
                                      Border.width fillWidth
                                      Border.cornerRadius 99.0
                                      Border.background p.Accent
                                      Border.horizontalAlignment HorizontalAlignment.Left ] ] ]
                    Grid.create
                        [ Grid.columnDefinitions "*,Auto,*"
                          Grid.children
                              [ TextBlock.create
                                    [ Grid.column 0
                                      TextBlock.text startLabel
                                      TextBlock.fontSize 10.5
                                      TextBlock.foreground p.Text2
                                      TextBlock.horizontalAlignment HorizontalAlignment.Left ]
                                TextBlock.create
                                    [ Grid.column 1
                                      TextBlock.text midLabel
                                      TextBlock.fontSize 10.5
                                      TextBlock.fontWeight FontWeight.SemiBold
                                      TextBlock.foreground p.AccentText
                                      TextBlock.horizontalAlignment HorizontalAlignment.Center ]
                                TextBlock.create
                                    [ Grid.column 2
                                      TextBlock.text endLabel
                                      TextBlock.fontSize 10.5
                                      TextBlock.foreground p.Text2
                                      TextBlock.horizontalAlignment HorizontalAlignment.Right ] ] ] ] ]

    let private renderDayTimeline (p: PanelPalette) (timeline: DayTimeline) : IView =
        let barWidth = 308.0

        let peakRects =
            timeline.PeakRanges
            |> List.map (fun (s, e) ->
                let left = s * barWidth
                let width = max 2.0 ((e - s) * barWidth)

                Border.create
                    [ Canvas.left left
                      Canvas.top 3.0
                      Border.width width
                      Border.height 5.0
                      Border.cornerRadius 2.0
                      Border.background p.RulerPeak ]
                :> IView)

        let nowLeft = max 1.5 (min (barWidth - 1.5) (timeline.NowRatio * barWidth)) - 1.5

        let nowMarker =
            Border.create
                [ Canvas.left nowLeft
                  Canvas.top 0.0
                  Border.width 3.0
                  Border.height 11.0
                  Border.cornerRadius 1.5
                  Border.background p.RulerNow
                  Border.borderBrush p.ShellBg
                  Border.borderThickness 0.5 ]
            :> IView

        let baseBar =
            Border.create
                [ Canvas.left 0.0
                  Canvas.top 3.0
                  Border.width barWidth
                  Border.height 5.0
                  Border.cornerRadius 99.0
                  Border.background p.RulerBase ]
            :> IView

        let ticks =
            let labelWidth = 28.0

            let dynamicHours =
                timeline.PeakRanges
                |> List.collect (fun (s, e) -> [ s; e ])
                |> List.distinct
                |> List.sort

            let tickPoints =
                if dynamicHours.IsEmpty then
                    [ (0.0, "00:00")
                      (0.25, "06:00")
                      (0.5, "12:00")
                      (0.75, "18:00")
                      (1.0, "24:00") ]
                else
                    let formatRatio (r: float) =
                        let totalMin = int (Math.Round(r * 1440.0))
                        let h, m = totalMin / 60, totalMin % 60
                        if m = 0 then $"%02d{h}:00" else $"%02d{h}:%02d{m}"

                    [ (0.0, "00:00") ]
                    @ (dynamicHours |> List.map (fun r -> r, formatRatio r))
                    @ [ (1.0, "24:00") ]
                    |> List.distinctBy fst

            tickPoints
            |> List.mapi (fun idx (ratio, text) ->
                let isFirst = idx = 0
                let isLast = idx = tickPoints.Length - 1

                let left, align =
                    if isFirst then
                        0.0, TextAlignment.Left
                    elif isLast then
                        barWidth - labelWidth, TextAlignment.Right
                    else
                        let rawLeft = ratio * barWidth - labelWidth / 2.0
                        max 0.0 (min (barWidth - labelWidth) rawLeft), TextAlignment.Center

                TextBlock.create
                    [ Canvas.left left
                      Canvas.top 0.0
                      TextBlock.width labelWidth
                      TextBlock.text text
                      TextBlock.textAlignment align
                      TextBlock.fontSize 8.5
                      TextBlock.foreground p.Text3 ]
                :> IView)

        StackPanel.create
            [ StackPanel.spacing 2.0
              StackPanel.margin (Thickness(0.0, 2.0, 0.0, 0.0))
              StackPanel.children
                  [ Canvas.create
                        [ Canvas.width barWidth
                          Canvas.height 11.0
                          Canvas.horizontalAlignment HorizontalAlignment.Left
                          Canvas.children (baseBar :: peakRects @ [ nowMarker ]) ]
                    Canvas.create
                        [ Canvas.width barWidth
                          Canvas.height 13.0
                          Canvas.horizontalAlignment HorizontalAlignment.Left
                          Canvas.children ticks ] ] ]

    let private renderHero (p: PanelPalette) (cardRadius: float) (state: PanelState) : IView =
        let avatarSource =
            match state.Period with
            | Peak -> peakBitmap.Value
            | OffPeak -> valleyBitmap.Value

        Border.create
            [ Border.background p.AccentBg
              Border.borderBrush p.AccentBorder
              Border.borderThickness 1.0
              Border.cornerRadius cardRadius
              Border.padding 12.0
              Border.child (
                  StackPanel.create
                      [ StackPanel.spacing 10.0
                        StackPanel.children
                            [ DockPanel.create
                                  [ DockPanel.lastChildFill true
                                    DockPanel.children
                                        [ Border.create
                                              [ DockPanel.dock Dock.Left
                                                Border.width 50.0
                                                Border.height 50.0
                                                Border.cornerRadius 10.0
                                                Border.clipToBounds true
                                                Border.borderBrush p.Border
                                                Border.borderThickness 1.0
                                                Border.margin (Thickness(0.0, 0.0, 11.0, 0.0))
                                                Border.child (
                                                    Image.create
                                                        [ Image.source avatarSource
                                                          Image.stretch Stretch.UniformToFill ]
                                                ) ]
                                          StackPanel.create
                                              [ DockPanel.dock Dock.Right
                                                StackPanel.horizontalAlignment HorizontalAlignment.Right
                                                StackPanel.verticalAlignment VerticalAlignment.Center
                                                StackPanel.margin (Thickness(6.0, 0.0, 0.0, 0.0))
                                                StackPanel.children
                                                    [ TextBlock.create
                                                          [ TextBlock.text state.CountdownLabel
                                                            TextBlock.fontSize 10.5
                                                            TextBlock.foreground p.Text3
                                                            TextBlock.horizontalAlignment HorizontalAlignment.Right ]
                                                      TextBlock.create
                                                          [ TextBlock.text state.CountdownValue
                                                            TextBlock.fontSize 22.0
                                                            TextBlock.fontWeight FontWeight.Bold
                                                            TextBlock.foreground p.AccentText
                                                            TextBlock.horizontalAlignment HorizontalAlignment.Right ] ] ]
                                          StackPanel.create
                                              [ StackPanel.verticalAlignment VerticalAlignment.Center
                                                StackPanel.spacing 3.0
                                                StackPanel.children
                                                    [ StackPanel.create
                                                          [ StackPanel.orientation Orientation.Horizontal
                                                            StackPanel.spacing 6.0
                                                            StackPanel.verticalAlignment VerticalAlignment.Center
                                                            StackPanel.children
                                                                [ TextBlock.create
                                                                      [ TextBlock.text state.PersonaName
                                                                        TextBlock.fontSize 16.0
                                                                        TextBlock.fontWeight FontWeight.Bold
                                                                        TextBlock.foreground p.Text
                                                                        TextBlock.verticalAlignment
                                                                            VerticalAlignment.Center ]
                                                                  Border.create
                                                                      [ Border.background p.Accent
                                                                        Border.cornerRadius 99.0
                                                                        Border.padding (Thickness(7.0, 1.5))
                                                                        Border.verticalAlignment
                                                                            VerticalAlignment.Center
                                                                        Border.child (
                                                                            TextBlock.create
                                                                                [ TextBlock.text state.BadgeText
                                                                                  TextBlock.fontSize 10.0
                                                                                  TextBlock.fontWeight
                                                                                      FontWeight.SemiBold
                                                                                  TextBlock.foreground p.BadgeText ]
                                                                        ) ] ] ]
                                                      TextBlock.create
                                                          [ TextBlock.text state.SubtitleText
                                                            TextBlock.fontSize 11.0
                                                            TextBlock.foreground p.Text2
                                                            TextBlock.textTrimming TextTrimming.CharacterEllipsis ] ] ] ] ]
                              renderProgressBar p state.Progress
                              renderDayTimeline p state.Timeline ] ]
              ) ]

    let private renderPricingCard
        (p: PanelPalette)
        (cardRadius: float)
        (state: PanelState)
        (localState: PanelUiLocalState)
        (actions: PanelActions)
        : IView =
        let discountBadge =
            match state.Period, state.Rules.OffPeakDiscountLabel with
            | OffPeak, Some text ->
                [ Border.create
                      [ Border.background p.AccentBg
                        Border.borderBrush p.AccentBorder
                        Border.borderThickness 1.0
                        Border.cornerRadius 4.0
                        Border.padding (Thickness(4.0, 0.5))
                        Border.verticalAlignment VerticalAlignment.Center
                        Border.child (
                            TextBlock.create
                                [ TextBlock.text text
                                  TextBlock.fontSize 9.5
                                  TextBlock.fontWeight FontWeight.SemiBold
                                  TextBlock.foreground p.AccentText ]
                        ) ]
                  :> IView ]
            | _ -> []

        let headerRow =
            Grid.create
                [ Grid.columnDefinitions "1.15*,1*,1.15*,0.85*"
                  Grid.margin (Thickness(11.0, 3.0, 11.0, 5.0))
                  Grid.children
                      [ TextBlock.create
                            [ Grid.column 0
                              TextBlock.text "模型"
                              TextBlock.fontSize 10.5
                              TextBlock.foreground p.Text3 ]
                        TextBlock.create
                            [ Grid.column 1
                              TextBlock.text "输入命中"
                              TextBlock.fontSize 10.5
                              TextBlock.foreground p.Text3
                              TextBlock.horizontalAlignment HorizontalAlignment.Right ]
                        TextBlock.create
                            [ Grid.column 2
                              TextBlock.text "输入未命中"
                              TextBlock.fontSize 10.5
                              TextBlock.foreground p.Text3
                              TextBlock.horizontalAlignment HorizontalAlignment.Right ]
                        TextBlock.create
                            [ Grid.column 3
                              TextBlock.text "输出"
                              TextBlock.fontSize 10.5
                              TextBlock.foreground p.Text3
                              TextBlock.horizontalAlignment HorizontalAlignment.Right ] ] ]
            :> IView

        let modelRows =
            state.Models
            |> List.mapi (fun idx model ->
                let pr = Domain.pricesOf state.Period model
                let isLast = idx = state.Models.Length - 1

                Border.create
                    [ Border.borderBrush p.Divider
                      Border.borderThickness (Thickness(0.0, 0.0, 0.0, if isLast then 0.0 else 1.0))
                      Border.padding (Thickness(11.0, 6.5))
                      Border.child (
                          Grid.create
                              [ Grid.columnDefinitions "1.15*,1*,1.15*,0.85*"
                                Grid.children
                                    [ TextBlock.create
                                          [ Grid.column 0
                                            TextBlock.text model.DisplayName
                                            TextBlock.fontSize 12.0
                                            TextBlock.fontWeight FontWeight.SemiBold
                                            TextBlock.foreground p.Text
                                            TextBlock.textTrimming TextTrimming.CharacterEllipsis ]
                                      TextBlock.create
                                          [ Grid.column 1
                                            TextBlock.text (Domain.fmtPrice pr.InputCacheHit)
                                            TextBlock.fontSize 12.0
                                            TextBlock.foreground p.Text2
                                            TextBlock.horizontalAlignment HorizontalAlignment.Right ]
                                      TextBlock.create
                                          [ Grid.column 2
                                            TextBlock.text (Domain.fmtPrice pr.InputCacheMiss)
                                            TextBlock.fontSize 12.0
                                            TextBlock.foreground p.Text2
                                            TextBlock.horizontalAlignment HorizontalAlignment.Right ]
                                      TextBlock.create
                                          [ Grid.column 3
                                            TextBlock.text (Domain.fmtPrice pr.Output)
                                            TextBlock.fontSize 12.0
                                            TextBlock.fontWeight FontWeight.Bold
                                            TextBlock.foreground p.Text
                                            TextBlock.horizontalAlignment HorizontalAlignment.Right ] ] ]
                      ) ]
                :> IView)

        let ruleDetailsView =
            if localState.RulesExpanded then
                let rows =
                    state.Rules.Rows
                    |> List.map (fun row ->
                        DockPanel.create
                            [ DockPanel.lastChildFill true
                              DockPanel.children
                                  [ TextBlock.create
                                        [ DockPanel.dock Dock.Left
                                          TextBlock.text row.Label
                                          TextBlock.fontSize 11.0
                                          TextBlock.foreground p.Text3
                                          TextBlock.margin (Thickness(0.0, 0.0, 10.0, 0.0)) ]
                                    TextBlock.create
                                        [ TextBlock.text row.Value
                                          TextBlock.fontSize 11.0
                                          TextBlock.fontWeight FontWeight.Medium
                                          TextBlock.foreground p.Text
                                          TextBlock.horizontalAlignment HorizontalAlignment.Right
                                          TextBlock.textWrapping TextWrapping.Wrap ] ] ]
                        :> IView)

                [ Border.create
                      [ Border.borderBrush p.Divider
                        Border.borderThickness (Thickness(0.0, 1.0, 0.0, 0.0))
                        Border.padding (Thickness(11.0, 7.0, 11.0, 9.0))
                        Border.child (StackPanel.create [ StackPanel.spacing 4.5; StackPanel.children rows ]) ]
                  :> IView ]
            else
                []

        let ruleBar =
            Border.create
                [ Border.background p.SubtleBg
                  Border.borderBrush p.Divider
                  Border.borderThickness (Thickness(0.0, 1.0, 0.0, 0.0))
                  Border.child (
                      StackPanel.create
                          [ StackPanel.children (
                                (Button.create
                                    [ Button.minWidth 0.0
                                      Button.minHeight 0.0
                                      Button.padding (Thickness(11.0, 6.5))
                                      Button.background hitBrush
                                      Button.borderThickness 0.0
                                      Button.cursor (new Input.Cursor(Input.StandardCursorType.Hand))
                                      Button.horizontalAlignment HorizontalAlignment.Stretch
                                      Button.horizontalContentAlignment HorizontalAlignment.Stretch
                                      Button.onClick (
                                          (fun _ ->
                                              actions.OnLocalStateChange(fun s ->
                                                  { s with
                                                      RulesExpanded = not s.RulesExpanded })),
                                          SubPatchOptions.Always
                                      )
                                      Button.content (
                                          DockPanel.create
                                              [ DockPanel.lastChildFill true
                                                DockPanel.isHitTestVisible false
                                                DockPanel.children
                                                    [ TextBlock.create
                                                          [ DockPanel.dock Dock.Right
                                                            TextBlock.text (
                                                                if localState.RulesExpanded then "收起 ▴" else "详情 ▾"
                                                            )
                                                            TextBlock.fontSize 10.5
                                                            TextBlock.fontWeight FontWeight.SemiBold
                                                            TextBlock.foreground p.Text3
                                                            TextBlock.margin (Thickness(8.0, 0.0, 0.0, 0.0))
                                                            TextBlock.isHitTestVisible false ]
                                                      TextBlock.create
                                                          [ TextBlock.text state.Rules.SummaryLine
                                                            TextBlock.fontSize 10.5
                                                            TextBlock.foreground p.Text2
                                                            TextBlock.textTrimming TextTrimming.CharacterEllipsis
                                                            TextBlock.isHitTestVisible false ] ] ]
                                      ) ]
                                :> IView)
                                :: ruleDetailsView
                            ) ]
                  ) ]
            :> IView

        Border.create
            [ Border.background p.CardBg
              Border.borderBrush p.Border
              Border.borderThickness 1.0
              Border.cornerRadius cardRadius
              Border.clipToBounds true
              Border.child (
                  StackPanel.create
                      [ StackPanel.children (
                            (DockPanel.create
                                [ DockPanel.margin (Thickness(11.0, 8.0, 11.0, 4.0))
                                  DockPanel.children
                                      [ TextBlock.create
                                            [ DockPanel.dock Dock.Right
                                              TextBlock.text $"{state.Currency} / 百万 tokens"
                                              TextBlock.fontSize 10.5
                                              TextBlock.foreground p.Text3
                                              TextBlock.verticalAlignment VerticalAlignment.Center ]
                                        StackPanel.create
                                            [ StackPanel.orientation Orientation.Horizontal
                                              StackPanel.spacing 6.0
                                              StackPanel.verticalAlignment VerticalAlignment.Center
                                              StackPanel.children (
                                                  (TextBlock.create
                                                      [ TextBlock.text "模型价格"
                                                        TextBlock.fontSize 11.5
                                                        TextBlock.fontWeight FontWeight.SemiBold
                                                        TextBlock.foreground p.Text2 ]
                                                  :> IView)
                                                  :: discountBadge
                                              ) ] ] ]
                            :> IView)
                            :: headerRow
                            :: (Border.create [ Border.height 1.0; Border.background p.Divider ] :> IView)
                            :: modelRows
                            @ [ ruleBar ]
                        ) ]
              ) ]

    let private miniLink (text: string) (fg: IBrush) (onClick: unit -> unit) : IView =
        Button.create
            [ Button.content text
              Button.minWidth 0.0
              Button.minHeight 0.0
              Button.fontSize 10.5
              Button.fontWeight FontWeight.Medium
              Button.foreground fg
              Button.background hitBrush
              Button.borderThickness 0.0
              Button.padding (Thickness(4.0, 2.0))
              Button.cursor (new Input.Cursor(Input.StandardCursorType.Hand))
              Button.onClick ((fun _ -> onClick ()), SubPatchOptions.Always) ]

    let private renderBalanceSnapshot
        (p: PanelPalette)
        (preferredCurrency: string)
        (snap: BalanceSnapshot)
        (isMuted: bool)
        : IView =
        let sorted = BalanceTypes.sortBalances preferredCurrency snap.Balances

        let primary =
            match sorted with
            | first :: _ ->
                let sym = BalanceTypes.currencySymbol first.Currency

                let availLabel, availFg, availBg =
                    if snap.IsAvailable then
                        "可用", p.OkText, p.OkBg
                    else
                        "余额不足", p.ErrText, p.ErrBg

                let extras =
                    sorted.Tail
                    |> List.map (fun extra ->
                        let esym = BalanceTypes.currencySymbol extra.Currency
                        $"{esym}{BalanceTypes.formatAmount extra.TotalBalance} {extra.Currency}")

                let breakdownText =
                    let baseText =
                        $"充值 {sym}{BalanceTypes.formatAmount first.ToppedUpBalance} · 赠送 {sym}{BalanceTypes.formatAmount first.GrantedBalance}"

                    if extras.IsEmpty then
                        baseText
                    else
                        baseText + " · " + String.concat " · " extras

                DockPanel.create
                    [ DockPanel.opacity (if isMuted then 0.65 else 1.0)
                      DockPanel.children
                          [ Border.create
                                [ DockPanel.dock Dock.Right
                                  Border.background availBg
                                  Border.cornerRadius 99.0
                                  Border.padding (Thickness(7.0, 2.0))
                                  Border.verticalAlignment VerticalAlignment.Top
                                  Border.child (
                                      StackPanel.create
                                          [ StackPanel.orientation Orientation.Horizontal
                                            StackPanel.spacing 4.0
                                            StackPanel.children
                                                [ Ellipse.create
                                                      [ Ellipse.width 5.0
                                                        Ellipse.height 5.0
                                                        Ellipse.fill availFg
                                                        Ellipse.verticalAlignment VerticalAlignment.Center ]
                                                  TextBlock.create
                                                      [ TextBlock.text availLabel
                                                        TextBlock.fontSize 10.5
                                                        TextBlock.fontWeight FontWeight.SemiBold
                                                        TextBlock.foreground availFg ] ] ]
                                  ) ]
                            StackPanel.create
                                [ StackPanel.spacing 2.0
                                  StackPanel.children
                                      [ StackPanel.create
                                            [ StackPanel.orientation Orientation.Horizontal
                                              StackPanel.spacing 4.0
                                              StackPanel.verticalAlignment VerticalAlignment.Bottom
                                              StackPanel.children
                                                  [ TextBlock.create
                                                        [ TextBlock.text
                                                              $"{sym}{BalanceTypes.formatAmount first.TotalBalance}"
                                                          TextBlock.fontSize 21.0
                                                          TextBlock.fontWeight FontWeight.Bold
                                                          TextBlock.foreground p.Text ]
                                                    TextBlock.create
                                                        [ TextBlock.text first.Currency
                                                          TextBlock.fontSize 11.0
                                                          TextBlock.fontWeight FontWeight.SemiBold
                                                          TextBlock.foreground p.Text3
                                                          TextBlock.margin (Thickness(0.0, 0.0, 0.0, 3.0)) ] ] ]
                                        TextBlock.create
                                            [ TextBlock.text breakdownText
                                              TextBlock.fontSize 10.5
                                              TextBlock.foreground p.Text3
                                              TextBlock.textTrimming TextTrimming.CharacterEllipsis ] ] ] ] ]
                :> IView
            | [] ->
                TextBlock.create
                    [ TextBlock.text "暂无余额记录"
                      TextBlock.fontSize 11.5
                      TextBlock.foreground p.Text3 ]
                :> IView

        primary

    let private renderKeyChip
        (p: PanelPalette)
        (keyMask: string)
        (suffixText: string)
        (showReplace: bool)
        (actions: PanelActions)
        : IView =
        Border.create
            [ Border.borderBrush p.Divider
              Border.borderThickness (Thickness(0.0, 1.0, 0.0, 0.0))
              Border.margin (Thickness(0.0, 8.0, 0.0, 0.0))
              Border.padding (Thickness(0.0, 7.0, 0.0, 0.0))
              Border.child (
                  DockPanel.create
                      [ DockPanel.children
                            [ StackPanel.create
                                  [ DockPanel.dock Dock.Right
                                    StackPanel.orientation Orientation.Horizontal
                                    StackPanel.spacing 4.0
                                    StackPanel.children (
                                        (if showReplace then
                                             [ miniLink "更换" p.Brand (fun () ->
                                                   actions.OnLocalStateChange(fun s ->
                                                       { s with
                                                           EditingApiKey = true
                                                           ApiKeyDraft = ""
                                                           ApiKeyLocalError = None })) ]
                                         else
                                             [])
                                        @ [ miniLink "清除" p.DangerText (fun () ->
                                                actions.OnLocalStateChange(fun s ->
                                                    { s with
                                                        EditingApiKey = false
                                                        ApiKeyDraft = ""
                                                        ApiKeyLocalError = None })

                                                actions.OnClearApiKey()) ]
                                    ) ]
                              StackPanel.create
                                  [ StackPanel.orientation Orientation.Horizontal
                                    StackPanel.spacing 4.0
                                    StackPanel.verticalAlignment VerticalAlignment.Center
                                    StackPanel.children
                                        [ TextBlock.create
                                              [ TextBlock.text "Key:"
                                                TextBlock.fontSize 10.5
                                                TextBlock.foreground p.Text3 ]
                                          TextBlock.create
                                              [ TextBlock.text keyMask
                                                TextBlock.fontSize 10.5
                                                TextBlock.fontFamily monoFont
                                                TextBlock.foreground p.Text2 ]
                                          TextBlock.create
                                              [ TextBlock.text suffixText
                                                TextBlock.fontSize 10.5
                                                TextBlock.foreground p.Text3 ] ] ] ] ]
              ) ]

    let private renderBalanceCard
        (p: PanelPalette)
        (cardRadius: float)
        (state: PanelState)
        (localState: PanelUiLocalState)
        (actions: PanelActions)
        : IView =
        let showForm =
            match state.Balance with
            | Unconfigured -> true
            | _ -> localState.EditingApiKey

        let isBalanceBusy =
            match state.Balance with
            | Loading _ -> true
            | _ -> false

        let bodyContent: IView =
            if showForm then
                let saveHandler () =
                    match actions.OnSaveApiKey localState.ApiKeyDraft with
                    | Ok() ->
                        actions.OnLocalStateChange(fun s ->
                            { s with
                                EditingApiKey = false
                                ApiKeyDraft = ""
                                ApiKeyLocalError = None })
                    | Error msg -> actions.OnLocalStateChange(fun s -> { s with ApiKeyLocalError = Some msg })

                let errorView =
                    match localState.ApiKeyLocalError with
                    | Some msg ->
                        [ TextBlock.create
                              [ TextBlock.text msg; TextBlock.fontSize 10.5; TextBlock.foreground p.ErrText ]
                          :> IView ]
                    | None -> []

                let cancelBtn =
                    match state.Balance with
                    | Unconfigured -> []
                    | _ ->
                        [ Button.create
                              [ DockPanel.dock Dock.Right
                                Button.content "取消"
                                Button.minWidth 0.0
                                Button.minHeight 0.0
                                Button.fontSize 11.0
                                Button.height 29.0
                                Button.horizontalContentAlignment HorizontalAlignment.Center
                                Button.verticalContentAlignment VerticalAlignment.Center
                                Button.padding (Thickness(8.0, 0.0))
                                Button.background p.SubtleBg
                                Button.foreground p.Text2
                                Button.borderBrush p.Border
                                Button.borderThickness 1.0
                                Button.cornerRadius 6.0
                                Button.cursor (new Input.Cursor(Input.StandardCursorType.Hand))
                                Button.onClick (
                                    (fun _ ->
                                        actions.OnLocalStateChange(fun s ->
                                            { s with
                                                EditingApiKey = false
                                                ApiKeyDraft = ""
                                                ApiKeyLocalError = None })),
                                    SubPatchOptions.Always
                                ) ]
                          :> IView ]

                StackPanel.create
                    [ StackPanel.spacing 6.0
                      StackPanel.children (
                          (DockPanel.create
                              [ DockPanel.lastChildFill true
                                DockPanel.children (
                                    cancelBtn
                                    @ [ Button.create
                                            [ DockPanel.dock Dock.Right
                                              Button.content "保存查询"
                                              Button.minWidth 0.0
                                              Button.minHeight 0.0
                                              Button.fontSize 11.5
                                              Button.fontWeight FontWeight.SemiBold
                                              Button.height 29.0
                                              Button.horizontalContentAlignment HorizontalAlignment.Center
                                              Button.verticalContentAlignment VerticalAlignment.Center
                                              Button.padding (Thickness(11.0, 0.0))
                                              Button.margin (
                                                  Thickness(6.0, 0.0, (if cancelBtn.IsEmpty then 0.0 else 5.0), 0.0)
                                              )
                                              Button.background p.Brand
                                              Button.foreground Brushes.White
                                              Button.borderThickness 0.0
                                              Button.cornerRadius 6.0
                                              Button.cursor (new Input.Cursor(Input.StandardCursorType.Hand))
                                              Button.onClick ((fun _ -> saveHandler ()), SubPatchOptions.Always) ]
                                        TextBox.create
                                            [ TextBox.text localState.ApiKeyDraft
                                              TextBox.placeHolderText "填入 DeepSeek API Key (sk-...)"
                                              TextBox.passwordChar '•'
                                              TextBox.fontSize 11.0
                                              TextBox.fontFamily monoFont
                                              TextBox.height 29.0
                                              TextBox.verticalContentAlignment VerticalAlignment.Center
                                              TextBox.padding (Thickness(8.0, 4.0))
                                              TextBox.background p.SubtleBg
                                              TextBox.foreground p.Text
                                              TextBox.borderBrush p.Border
                                              TextBox.cornerRadius 6.0
                                              TextBox.onKeyDown (
                                                  (fun e ->
                                                      if e.Key = Key.Enter then
                                                          saveHandler ()
                                                          e.Handled <- true),
                                                  SubPatchOptions.Always
                                              )
                                              TextBox.onTextChanged (
                                                  (fun txt ->
                                                      let safe = if isNull txt then "" else txt

                                                      actions.OnLocalStateChange(fun s ->
                                                          { s with
                                                              ApiKeyDraft = safe
                                                              ApiKeyLocalError = None })),
                                                  SubPatchOptions.Always
                                              ) ] ]
                                ) ]
                          :> IView)
                          :: errorView
                          @ [ TextBlock.create
                                  [ TextBlock.text "仅本地安全保存（Keychain / DPAPI），直连官方余额接口"
                                    TextBlock.fontSize 10.5
                                    TextBlock.foreground p.Text3
                                    TextBlock.textWrapping TextWrapping.Wrap ]
                              :> IView ]
                      ) ]
            else
                match state.Balance with
                | Unconfigured -> TextBlock.create [ TextBlock.text "" ] :> IView
                | Loaded(keyMask, snap) ->
                    let timeText = snap.FetchedAt.ToLocalTime().ToString("HH:mm")

                    StackPanel.create
                        [ StackPanel.children
                              [ renderBalanceSnapshot p state.Currency snap false
                                renderKeyChip p keyMask $"· {timeText} 更新" true actions ] ]
                | Loading(keyMask, cached) ->
                    match cached with
                    | Some snap ->
                        StackPanel.create
                            [ StackPanel.children
                                  [ renderBalanceSnapshot p state.Currency snap true
                                    renderKeyChip p keyMask "· 查询中…" true actions ] ]
                    | None ->
                        StackPanel.create
                            [ StackPanel.children
                                  [ TextBlock.create
                                        [ TextBlock.text "正在查询账户余额…"
                                          TextBlock.fontSize 11.5
                                          TextBlock.foreground p.Text3 ]
                                    renderKeyChip p keyMask "" true actions ] ]
                | Failed(keyMask, err, cached) ->
                    let cachedBlock =
                        match cached with
                        | Some snap ->
                            [ Border.create
                                  [ Border.margin (Thickness(0.0, 6.0, 0.0, 0.0))
                                    Border.child (renderBalanceSnapshot p state.Currency snap true) ]
                              :> IView ]
                        | None -> []

                    StackPanel.create
                        [ StackPanel.children (
                              (Border.create
                                  [ Border.background p.ErrBg
                                    Border.borderBrush p.ErrBorder
                                    Border.borderThickness 1.0
                                    Border.cornerRadius 7.0
                                    Border.padding (Thickness(9.0, 6.5))
                                    Border.child (
                                        DockPanel.create
                                            [ DockPanel.children
                                                  [ StackPanel.create
                                                        [ DockPanel.dock Dock.Right
                                                          StackPanel.orientation Orientation.Horizontal
                                                          StackPanel.spacing 4.0
                                                          StackPanel.verticalAlignment VerticalAlignment.Center
                                                          StackPanel.children
                                                              [ miniLink "重试" p.Brand actions.OnRefreshBalance
                                                                miniLink "修改" p.Brand (fun () ->
                                                                    actions.OnLocalStateChange(fun s ->
                                                                        { s with
                                                                            EditingApiKey = true
                                                                            ApiKeyDraft = ""
                                                                            ApiKeyLocalError = None })) ] ]
                                                    TextBlock.create
                                                        [ TextBlock.text (BalanceTypes.formatError err)
                                                          TextBlock.fontSize 11.0
                                                          TextBlock.foreground p.ErrText
                                                          TextBlock.verticalAlignment VerticalAlignment.Center
                                                          TextBlock.textWrapping TextWrapping.Wrap ] ] ]
                                    ) ]
                              :> IView)
                              :: cachedBlock
                              @ [ renderKeyChip p keyMask "" false actions ]
                          ) ]

        let showRefreshBtn =
            match state.Balance with
            | Unconfigured -> false
            | _ -> not showForm

        Border.create
            [ Border.background p.CardBg
              Border.borderBrush p.Border
              Border.borderThickness 1.0
              Border.cornerRadius cardRadius
              Border.child (
                  StackPanel.create
                      [ StackPanel.children
                            [ DockPanel.create
                                  [ DockPanel.margin (Thickness(11.0, 7.0, 8.0, 4.0))
                                    DockPanel.children (
                                        (if showRefreshBtn then
                                             [ Border.create
                                                   [ DockPanel.dock Dock.Right
                                                     Border.child (
                                                         refreshIconButton
                                                             p
                                                             22.0
                                                             "刷新余额"
                                                             isBalanceBusy
                                                             actions.OnRefreshBalance
                                                     ) ]
                                               :> IView ]
                                         else
                                             [])
                                        @ [ TextBlock.create
                                                [ TextBlock.text "账户余额"
                                                  TextBlock.fontSize 11.5
                                                  TextBlock.fontWeight FontWeight.SemiBold
                                                  TextBlock.foreground p.Text2
                                                  TextBlock.verticalAlignment VerticalAlignment.Center ]
                                            :> IView ]
                                    ) ]
                              Border.create
                                  [ Border.padding (Thickness(11.0, 2.0, 11.0, 10.0)); Border.child bodyContent ] ] ]
              ) ]

    let private renderFooter (p: PanelPalette) (state: PanelState) (actions: PanelActions) : IView =
        let syncText =
            match state.LastSyncAt with
            | Some ts ->
                let hhmm = ts.ToLocalTime().ToString("HH:mm")
                $"{PanelState.sourceLabel state.Source} · {hhmm} 同步"
            | None -> $"{PanelState.sourceLabel state.Source} 数据"

        let statusText =
            if state.IsRefreshingPricing then "正在同步定价…"
            elif state.CalendarOutdated then $"{syncText} · 日历待更新"
            elif state.PricingError.IsSome then $"{syncText} · 拉取失败"
            else syncText

        let dotBrush =
            if state.PricingError.IsSome || state.CalendarOutdated then
                brush "#FFF59E0B"
            else
                brush "#FF10B981"

        DockPanel.create
            [ DockPanel.margin (Thickness(3.0, 1.0, 3.0, 0.0))
              DockPanel.children
                  [ StackPanel.create
                        [ DockPanel.dock Dock.Right
                          StackPanel.orientation Orientation.Horizontal
                          StackPanel.spacing 8.0
                          StackPanel.verticalAlignment VerticalAlignment.Center
                          StackPanel.children
                              [ miniLink "官方定价 ↗" p.Brand actions.OnOpenOfficialPricing
                                Border.create
                                    [ Border.width 1.0
                                      Border.height 10.0
                                      Border.background p.Divider
                                      Border.verticalAlignment VerticalAlignment.Center ]
                                miniLink "退出" p.Text2 actions.OnQuit ] ]
                    StackPanel.create
                        [ StackPanel.orientation Orientation.Horizontal
                          StackPanel.spacing 5.0
                          StackPanel.verticalAlignment VerticalAlignment.Center
                          StackPanel.children
                              [ Ellipse.create
                                    [ Ellipse.width 6.0
                                      Ellipse.height 6.0
                                      Ellipse.fill dotBrush
                                      Ellipse.verticalAlignment VerticalAlignment.Center ]
                                TextBlock.create
                                    [ TextBlock.text statusText
                                      TextBlock.fontSize 10.5
                                      TextBlock.foreground p.Text3
                                      TextBlock.textTrimming TextTrimming.CharacterEllipsis ] ] ] ] ]

    let view
        (platformStyle: PanelPlatformStyle)
        (isDark: bool)
        (caretCenterOffsetDip: float)
        (state: PanelState)
        (localState: PanelUiLocalState)
        (actions: PanelActions)
        : IView =
        let p = palette isDark state.Period

        let outerRadius, cardRadius, showCaret =
            match platformStyle with
            | MacOSStyle -> 14.0, 11.0, true
            | WindowsStyle -> 8.0, 6.0, false

        let shell =
            Border.create
                [ Border.width 360.0
                  Border.background p.ShellBg
                  Border.borderBrush p.Border
                  Border.borderThickness 1.0
                  Border.cornerRadius outerRadius
                  Border.padding (Thickness(13.0, 11.0, 13.0, 11.0))
                  Border.child (
                      ScrollViewer.create
                          [ ScrollViewer.verticalScrollBarVisibility ScrollBarVisibility.Auto
                            ScrollViewer.horizontalScrollBarVisibility ScrollBarVisibility.Disabled
                            ScrollViewer.content (
                                StackPanel.create
                                    [ StackPanel.spacing 8.5
                                      StackPanel.children
                                          [ renderHeader p state actions
                                            renderHero p cardRadius state
                                            renderPricingCard p cardRadius state localState actions
                                            renderBalanceCard p cardRadius state localState actions
                                            Grid.create
                                                [ Grid.columnDefinitions "*,8,*"
                                                  Grid.children
                                                      [ Border.create
                                                            [ Grid.column 0
                                                              Border.child (
                                                                  pillToggle
                                                                      p
                                                                      "开机启动"
                                                                      state.AutostartEnabled
                                                                      cardRadius
                                                                      actions.OnToggleAutostart
                                                              ) ]
                                                        Border.create
                                                            [ Grid.column 2
                                                              Border.child (
                                                                  pillToggle
                                                                      p
                                                                      "切换提醒"
                                                                      state.SwitchNotifyEnabled
                                                                      cardRadius
                                                                      actions.OnToggleSwitchNotify
                                                              ) ] ] ]
                                            renderFooter p state actions ] ]
                            ) ]
                  ) ]

        if showCaret then
            let caretX = max 20.0 (min 332.0 caretCenterOffsetDip) - 7.0

            StackPanel.create
                [ StackPanel.spacing -1.0
                  StackPanel.children
                      [ Canvas.create
                            [ Canvas.width 360.0
                              Canvas.height 8.0
                              Canvas.children
                                  [ Polygon.create
                                        [ Canvas.left caretX
                                          Canvas.top 0.0
                                          Polygon.points [ Point(7.0, 0.0); Point(14.0, 8.0); Point(0.0, 8.0) ]
                                          Polygon.fill p.ShellBg
                                          Polygon.stroke p.Border
                                          Polygon.strokeThickness 1.0 ] ] ]
                        shell ] ]
        else
            shell
