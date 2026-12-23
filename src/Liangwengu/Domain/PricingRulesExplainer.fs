namespace Liangwengu

open System

type RuleDetailRow = { Label: string; Value: string }

type PricingRuleExplanation =
    { SummaryLine: string
      Rows: RuleDetailRow list
      OffPeakDiscountLabel: string option }

module PricingRulesExplainer =

    let private timezoneLabel (tz: string) =
        match tz with
        | "Asia/Shanghai" -> "北京时间 (Asia/Shanghai)"
        | "UTC" -> "协调世界时 (UTC)"
        | other -> other

    let private formatWindows (windows: TimeWindow list) (separator: string) =
        windows |> List.map (fun w -> $"{w.Start}–{w.End}") |> String.concat separator

    let private computeOffPeakDiscountLabel (models: ModelPrices list) : string option =
        let ratios =
            models
            |> List.choose (fun m ->
                if m.Peak.Output > 0m && m.OffPeak.Output < m.Peak.Output then
                    Some(Math.Round((1m - m.OffPeak.Output / m.Peak.Output) * 100m, 0, MidpointRounding.AwayFromZero))
                else
                    None)

        if ratios.Length = models.Length && not ratios.IsEmpty then
            let distinct = ratios |> List.distinct

            if distinct.Length = 1 && distinct.Head > 0m then
                Some $"较峰价 -{int distinct.Head}%%"
            else
                None
        else
            None

    /// 根据 pricing.json schema 动态生成规则摘要与可展开详情
    let explain (snapshot: PricingSnapshot) : PricingRuleExplanation =
        let policy = snapshot.PeakPolicy
        let windowsSlash = formatWindows policy.Windows " / "
        let windowsEnum = formatWindows policy.Windows "、"

        let summary =
            match policy.WeekdaysOnly, policy.HolidayCalendar with
            | true, Some _ -> $"规则：工作日 {windowsSlash} 高峰，节假日全天谷价"
            | true, None -> $"规则：工作日 {windowsSlash} 高峰，周末全天谷价"
            | false, Some _ -> $"规则：每日 {windowsSlash} 高峰，节假日全天谷价"
            | false, None -> $"规则：每日 {windowsSlash} 高峰，其余时间谷价"

        let effectiveRuleText = if policy.WeekdaysOnly then "仅工作日生效，周末全天谷价" else "每日生效（含周末）"

        let baseRows =
            [ { Label = "计费时区"
                Value = timezoneLabel policy.Timezone }
              { Label = "高峰窗口"; Value = windowsEnum }
              { Label = "生效规则"
                Value = effectiveRuleText } ]

        let calendarRows =
            match policy.HolidayCalendar with
            | Some cal ->
                [ { Label = "法定节假日"
                    Value = $"全天谷价（已排除 {cal.ExcludedDates.Length} 天）" }
                  { Label = "日历覆盖"
                    Value = $"{cal.CoveredFrom} ~ {cal.CoveredThrough}" } ]
            | None -> []

        let schemaRow =
            { Label = "数据协议"
              Value = $"pricing.json · schema v{snapshot.SchemaVersion}" }

        { SummaryLine = summary
          Rows = baseRows @ calendarRows @ [ schemaRow ]
          OffPeakDiscountLabel = computeOffPeakDiscountLabel snapshot.Models }
