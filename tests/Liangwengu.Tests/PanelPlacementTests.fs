module Liangwengu.Tests.PanelPlacementTests

open Liangwengu
open Xunit

[<Theory>]
[<InlineData(1432, 1263, 180)>]
[<InlineData(2512, 2188, 335)>]
let ``macOS Retina 菜单栏按钮与箭头使用相同的屏幕坐标`` (buttonX: int, windowX: int, caretX: int) =
    // 2560 × 1440 点，渲染倍率为 2，但窗口和工作区都使用点。
    let anchor = PanelPlacement.fromAppKitRect 1440.0 (float buttonX) 1414.0 22.0 22.0

    let result =
        PanelPlacement.compute
            { PanelWidthDip = 360.0
              PanelHeightDip = 509.0
              GapDip = 12.0
              MarginDip = 12.0
              AnchorRect = Some anchor
              ClickPoint = None
              PreferredEdge = Top
              TargetScreen =
                { WorkingArea =
                    { X = 0
                      Y = 30
                      Width = 2560
                      Height = 1347 }
                  Scaling = 1.0 } }

    Assert.Equal(4, anchor.Y)
    Assert.Equal(windowX, result.Position.X)
    Assert.Equal(42, result.Position.Y)
    Assert.Equal(float caretX, result.CaretCenterOffsetDip)
    Assert.Equal(buttonX + 11, result.Position.X + int result.CaretCenterOffsetDip)

[<Fact>]
let ``compute Windows 底部托盘置于图标上方并钳制右边距`` () =
    let res =
        PanelPlacement.compute
            { PanelWidthDip = 360.0
              PanelHeightDip = 460.0
              GapDip = 8.0
              MarginDip = 8.0
              AnchorRect =
                Some
                    { X = 1800
                      Y = 1032
                      Width = 32
                      Height = 48 }
              ClickPoint = None
              PreferredEdge = Bottom
              TargetScreen =
                { WorkingArea =
                    { X = 0
                      Y = 0
                      Width = 1920
                      Height = 1032 }
                  Scaling = 1.0 } }

    Assert.Equal(Bottom, res.ActualEdge)
    Assert.Equal(1920 - 8 - 360, res.Position.X)
    Assert.Equal(1032 - 8 - 460, res.Position.Y)

[<Fact>]
let ``compute 负坐标副屏混合 DPI 正常定位`` () =
    let res =
        PanelPlacement.compute
            { PanelWidthDip = 360.0
              PanelHeightDip = 400.0
              GapDip = 8.0
              MarginDip = 8.0
              AnchorRect =
                Some
                    { X = -400
                      Y = 0
                      Width = 44
                      Height = 48 }
              ClickPoint = None
              PreferredEdge = Top
              TargetScreen =
                { WorkingArea =
                    { X = -1920
                      Y = 48
                      Width = 1920
                      Height = 1032 }
                  Scaling = 2.0 } }

    Assert.Equal(Top, res.ActualEdge)
    Assert.True(res.Position.X >= -1920 + 16)
    Assert.True(res.Position.X + 720 <= -16)
    Assert.Equal(48 + 16, res.Position.Y)

[<Fact>]
let ``compute 首选边空间不足时自动翻转`` () =
    let res =
        PanelPlacement.compute
            { PanelWidthDip = 360.0
              PanelHeightDip = 460.0
              GapDip = 8.0
              MarginDip = 8.0
              AnchorRect =
                Some
                    { X = 1500
                      Y = 0
                      Width = 32
                      Height = 40 }
              ClickPoint = None
              PreferredEdge = Bottom
              TargetScreen =
                { WorkingArea =
                    { X = 0
                      Y = 40
                      Width = 1920
                      Height = 1040 }
                  Scaling = 1.0 } }

    Assert.Equal(Top, res.ActualEdge)
    Assert.Equal(48, res.Position.Y)

[<Fact>]
let ``compute 展开高度变高后底部仍保持固定间距`` () =
    let makeReq heightDip =
        { PanelWidthDip = 360.0
          PanelHeightDip = heightDip
          GapDip = 12.0
          MarginDip = 12.0
          AnchorRect = None
          ClickPoint = Some { X = 1750; Y = 1176 }
          PreferredEdge = Bottom
          TargetScreen =
            { WorkingArea =
                { X = 0
                  Y = 0
                  Width = 1920
                  Height = 1152 }
              Scaling = 1.0 } }

    let collapsed = PanelPlacement.compute (makeReq 500.0)
    let expanded = PanelPlacement.compute (makeReq 640.0)

    Assert.Equal(1152 - 12, collapsed.Position.Y + 500)
    Assert.Equal(1152 - 12, expanded.Position.Y + 640)
    Assert.True(expanded.Position.Y < collapsed.Position.Y)
