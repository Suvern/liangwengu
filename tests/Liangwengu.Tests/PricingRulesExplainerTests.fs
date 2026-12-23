module Liangwengu.Tests.PricingRulesExplainerTests

open System
open Liangwengu
open Xunit

let private makeSnapshot (version: int) (tz: string) (weekdaysOnly: bool) (cal: HolidayCalendar option) =
    { SchemaVersion = version
      SourceHash = "sha256:" + String('b', 64)
      Currency = "CNY"
      PeakPolicy =
        { Timezone = tz
          WeekdaysOnly = weekdaysOnly
          Windows = [ { Start = "09:00"; End = "12:00" }; { Start = "14:00"; End = "18:00" } ]
          HolidayCalendar = cal }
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
                Output = 4m } }
          { ModelId = "deepseek-v4-pro"
            DisplayName = "V4 Pro"
            Peak =
              { InputCacheHit = 0.3m
                InputCacheMiss = 9m
                Output = 27m }
            OffPeak =
              { InputCacheHit = 0.15m
                InputCacheMiss = 4.5m
                Output = 13.5m } } ] }

[<Fact>]
let ``explain schema v2 生成完整规则摘要与详情行`` () =
    let cal =
        { CoveredFrom = "2026-01-01"
          CoveredThrough = "2027-12-31"
          ExcludedDates = [ "2026-01-01"; "2026-01-02" ] }

    let exp =
        PricingRulesExplainer.explain (makeSnapshot 2 "Asia/Shanghai" true (Some cal))

    Assert.Equal("规则：工作日 09:00–12:00 / 14:00–18:00 高峰，节假日全天谷价", exp.SummaryLine)
    Assert.Equal(Some "较峰价 -50%", exp.OffPeakDiscountLabel)
    Assert.Equal(6, exp.Rows.Length)
    Assert.Contains(exp.Rows, fun r -> r.Label = "计费时区" && r.Value = "北京时间 (Asia/Shanghai)")
    Assert.Contains(exp.Rows, fun r -> r.Label = "法定节假日" && r.Value = "全天谷价（已排除 2 天）")
    Assert.Contains(exp.Rows, fun r -> r.Label = "数据协议" && r.Value = "pricing.json · schema v2")

[<Fact>]
let ``explain schema v1 不含节假日行`` () =
    let exp = PricingRulesExplainer.explain (makeSnapshot 1 "UTC" true None)
    Assert.Equal("规则：工作日 09:00–12:00 / 14:00–18:00 高峰，周末全天谷价", exp.SummaryLine)
    Assert.Equal(4, exp.Rows.Length)
    Assert.DoesNotContain(exp.Rows, fun r -> r.Label = "法定节假日")
    Assert.Contains(exp.Rows, fun r -> r.Label = "计费时区" && r.Value = "协调世界时 (UTC)")

[<Fact>]
let ``explain 各模型折扣比例不一致时隐藏统一折扣徽章`` () =
    let snap = makeSnapshot 1 "UTC" false None

    let mixed =
        { snap with
            Models =
                [ snap.Models[0]
                  { snap.Models[1] with
                      OffPeak =
                          { snap.Models[1].OffPeak with
                              Output = 20m } } ] }

    let exp = PricingRulesExplainer.explain mixed
    Assert.Equal("规则：每日 09:00–12:00 / 14:00–18:00 高峰，其余时间谷价", exp.SummaryLine)
    Assert.True(exp.OffPeakDiscountLabel.IsNone)
