namespace Liangwengu

open System

type PixelRectI =
    { X: int
      Y: int
      Width: int
      Height: int }

type PixelPointI = { X: int; Y: int }

type ScreenArea =
    { WorkingArea: PixelRectI
      Scaling: float }

type PanelEdge =
    | Top
    | Bottom

type PanelPlacementRequest =
    { PanelWidthDip: float
      PanelHeightDip: float
      GapDip: float
      MarginDip: float
      AnchorRect: PixelRectI option
      ClickPoint: PixelPointI option
      PreferredEdge: PanelEdge
      TargetScreen: ScreenArea }

type PanelPlacementResult =
    { Position: PixelPointI
      ActualEdge: PanelEdge
      CaretCenterOffsetDip: float }

module PanelPlacement =

    /// AppKit 和 Avalonia 的 macOS 窗口位置都以点为单位，只需按主屏顶边翻转 Y 轴。
    let fromAppKitRect (primaryHeight: float) (x: float) (y: float) (width: float) (height: float) : PixelRectI =
        { X = int (Math.Round x)
          Y = int (Math.Round(primaryHeight - y - height))
          Width = int (Math.Round width)
          Height = int (Math.Round height) }

    let private clamp (minVal: int) (maxVal: int) (value: int) =
        if maxVal < minVal then
            minVal
        else
            max minVal (min maxVal value)

    /// 在 Avalonia 屏幕坐标系中计算 Panel 左上角，支持多屏负坐标、混合 DPI、上下翻转与工作区四边钳制
    let compute (req: PanelPlacementRequest) : PanelPlacementResult =
        let scale =
            if req.TargetScreen.Scaling <= 0.0 then
                1.0
            else
                req.TargetScreen.Scaling

        let panelW = int (Math.Round(req.PanelWidthDip * scale))
        let panelH = int (Math.Round(req.PanelHeightDip * scale))
        let gap = int (Math.Round(req.GapDip * scale))
        let margin = int (Math.Round(req.MarginDip * scale))
        let work = req.TargetScreen.WorkingArea

        let workLeft = work.X + margin
        let workRight = work.X + work.Width - margin
        let workTop = work.Y + margin
        let workBottom = work.Y + work.Height - margin

        let anchorCenterX, anchorTopY, anchorBottomY =
            match req.AnchorRect, req.ClickPoint with
            | Some r, _ -> r.X + r.Width / 2, r.Y, r.Y + r.Height
            | None, Some p -> p.X, p.Y, p.Y
            | None, None ->
                let fallbackX = workRight - panelW / 2

                match req.PreferredEdge with
                | Top -> fallbackX, workTop, workTop
                | Bottom -> fallbackX, workBottom, workBottom

        // 水平居中于锚点，并钳制到工作区左右边界
        let desiredX = anchorCenterX - panelW / 2
        let clampedX = clamp workLeft (workRight - panelW) desiredX

        // 垂直优先使用首选边，空间不足时自动翻转
        let topCandidateY = anchorBottomY + gap
        let bottomCandidateY = anchorTopY - gap - panelH

        let actualEdge, desiredY =
            match req.PreferredEdge with
            | Top ->
                if topCandidateY + panelH <= workBottom then
                    Top, topCandidateY
                elif bottomCandidateY >= workTop then
                    Bottom, bottomCandidateY
                else
                    Top, topCandidateY
            | Bottom ->
                if bottomCandidateY >= workTop then
                    Bottom, bottomCandidateY
                elif topCandidateY + panelH <= workBottom then
                    Top, topCandidateY
                else
                    Bottom, bottomCandidateY

        let clampedY = clamp workTop (workBottom - panelH) desiredY

        // 计算 macOS 顶部尖角相对于 Panel 左边界的水平偏移（DIP）
        let caretPx = anchorCenterX - clampedX
        let caretMinPx = int (Math.Round(24.0 * scale))
        let caretMaxPx = max caretMinPx (panelW - caretMinPx)
        let clampedCaretPx = clamp caretMinPx caretMaxPx caretPx

        { Position = { X = clampedX; Y = clampedY }
          ActualEdge = actualEdge
          CaretCenterOffsetDip = float clampedCaretPx / scale }
