module Liangwengu.Tests.SwitchNotifierTests

open System
open Liangwengu
open Liangwengu.Application
open Xunit

let private snap: PricingSnapshot =
    { SchemaVersion = 2
      SourceHash = "sha256:" + String('c', 64)
      Currency = "CNY"
      PeakPolicy =
        { Timezone = "Asia/Shanghai"
          WeekdaysOnly = true
          Windows = [ { Start = "09:00"; End = "12:00" }; { Start = "14:00"; End = "18:00" } ]
          HolidayCalendar = None }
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

[<Fact>]
let ``SwitchNotifier 初始化和相同状态不发送通知`` () =
    let s1, n1 = SwitchNotifier.evaluate true snap OffPeak SwitchNotifier.initial
    Assert.True(n1.IsNone)
    let _, n2 = SwitchNotifier.evaluate true snap OffPeak s1
    Assert.True(n2.IsNone)

[<Fact>]
let ``SwitchNotifier 开启且状态切换时只发一次通知`` () =
    let s0 = SwitchNotifier.syncWithoutNotify OffPeak
    let s1, n1 = SwitchNotifier.evaluate true snap Peak s0
    Assert.True(n1.IsSome)
    let title, body = n1.Value
    Assert.Contains("高峰", title)
    Assert.Contains("Flash", body)

    let _, n2 = SwitchNotifier.evaluate true snap Peak s1
    Assert.True(n2.IsNone)

[<Fact>]
let ``SwitchNotifier 关闭提醒时不发通知但仍推进状态`` () =
    let s0 = SwitchNotifier.syncWithoutNotify OffPeak
    let s1, n1 = SwitchNotifier.evaluate false snap Peak s0
    Assert.True(n1.IsNone)
    Assert.Equal(Some Peak, s1.LastPeriod)
