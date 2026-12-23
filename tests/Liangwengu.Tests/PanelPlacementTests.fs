module Liangwengu.Tests.PanelPlacementTests

open Liangwengu
open Xunit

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
