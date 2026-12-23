module Liangwengu.Tests.PanelStateTests

open System
open Liangwengu
open Xunit

let private chinaSnapshot: PricingSnapshot =
    { SchemaVersion = 2
      SourceHash = "sha256:" + String('a', 64)
      Currency = "CNY"
      PeakPolicy =
        { Timezone = "Asia/Shanghai"
          WeekdaysOnly = true
          Windows = [ { Start = "09:00"; End = "12:00" }; { Start = "14:00"; End = "18:00" } ]
          HolidayCalendar =
            Some
                { CoveredFrom = "2026-01-01"
                  CoveredThrough = "2027-12-31"
                  ExcludedDates = [ "2026-10-01"; "2026-10-02"; "2026-10-03" ] } }
      Models =
        [ { ModelId = "deepseek-flash"
            DisplayName = "Flash"
            Peak =
              { InputCacheHit = 0.04m
                InputCacheMiss = 2m
                Output = 8m }
            OffPeak =
              { InputCacheHit = 0.02m
                InputCacheMiss = 1m
                Output = 4m } } ] }

let private bj (y: int) (m: int) (d: int) (hh: int) (mm: int) =
    DateTimeOffset(y, m, d, hh, mm, 0, TimeSpan.FromHours 8.0)

[<Fact>]
let ``segmentProgress 日内谷段计算准确`` () =
    // 周二 13:02（12:00 -> 14:00，已过 62/120 = 51.67%）
    let prog =
        Domain.segmentProgress chinaSnapshot.PeakPolicy (bj 2026 8 18 13 2)
        |> Option.get

    Assert.Equal(Peak, prog.NextPeriod)
    Assert.Equal("12:00 谷始", prog.StartLabel)
    Assert.Equal("14:00 峰始", prog.EndLabel)
    Assert.Equal(52, prog.ElapsedPercent)
    Assert.Equal(TimeSpan.FromMinutes 58.0, prog.Remaining)

[<Fact>]
let ``segmentProgress 日内峰段计算准确`` () =
    // 周二 17:02（14:00 -> 18:00，已过 182/240 = 75.83%）
    let prog =
        Domain.segmentProgress chinaSnapshot.PeakPolicy (bj 2026 8 18 17 2)
        |> Option.get

    Assert.Equal(OffPeak, prog.NextPeriod)
    Assert.Equal("14:00 峰始", prog.StartLabel)
    Assert.Equal("18:00 谷始", prog.EndLabel)
    Assert.Equal(76, prog.ElapsedPercent)
    Assert.Equal(TimeSpan.FromMinutes 58.0, prog.Remaining)

[<Fact>]
let ``segmentProgress 周末跨日谷段显示星期标签`` () =
    // 2026-08-22 周六 12:00：上个边界周五 18:00，下个边界周一 09:00
    let prog =
        Domain.segmentProgress chinaSnapshot.PeakPolicy (bj 2026 8 22 12 0)
        |> Option.get

    Assert.Equal(Peak, prog.NextPeriod)
    Assert.Equal("周五 18:00", prog.StartLabel)
    Assert.Equal("周一 09:00", prog.EndLabel)
    Assert.True(prog.ElapsedRatio > 0.25 && prog.ElapsedRatio < 0.35)

[<Fact>]
let ``dayTimeline 工作日包含两个高峰区间`` () =
    let tl = Domain.dayTimeline chinaSnapshot.PeakPolicy (bj 2026 8 18 12 0)
    Assert.False(tl.IsAllDayOffPeak)
    Assert.Equal(2, tl.PeakRanges.Length)
    Assert.Equal(0.5, tl.NowRatio, 3)

[<Fact>]
let ``dayTimeline 节假日全天谷价无高峰块`` () =
    let tl = Domain.dayTimeline chinaSnapshot.PeakPolicy (bj 2026 10 1 10 0)
    Assert.True(tl.IsAllDayOffPeak)
    Assert.Empty(tl.PeakRanges)

[<Fact>]
let ``面板标题和价签在工作日 18 点同步切换`` () =
    let stateAt hour minute =
        PanelState.build chinaSnapshot (bj 2026 8 18 hour minute) Bundled None false None Unconfigured false false

    let peak = stateAt 17 59
    let valley = stateAt 18 0
    Assert.Equal("梁文峰", peak.PersonaName)
    Assert.Equal("峰价", peak.BadgeText)
    Assert.Equal("梁文谷", valley.PersonaName)
    Assert.Equal("谷价", valley.BadgeText)

[<Fact>]
let ``PanelState.build 在日历过期时仍展示有效峰谷并标记 CalendarOutdated`` () =
    let state =
        PanelState.build
            chinaSnapshot
            (bj 2028 1 3 10 0) // 周一 10:00（超出 2027-12-31）
            Remote
            (Some(bj 2026 8 18 12 50))
            false
            None
            Unconfigured
            true
            false

    Assert.Equal(Peak, state.Period)
    Assert.Equal("梁文峰", state.PersonaName)
    Assert.True(state.CalendarOutdated)
    Assert.Equal("远端", PanelState.sourceLabel state.Source)
