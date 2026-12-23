namespace Liangwengu

open System
open System.Globalization

/// 计费时段（仅峰 / 谷两种显示状态）
type Period =
    | Peak
    | OffPeak

/// 当前时段进度条模型
type SegmentProgress =
    { StartAt: DateTimeOffset
      EndAt: DateTimeOffset
      StartLabel: string
      EndLabel: string
      ElapsedRatio: float
      ElapsedPercent: int
      Remaining: TimeSpan
      NextPeriod: Period }

/// 24 小时峰谷时间轴模型（按策略时区的当日 00:00-24:00）
type DayTimeline =
    { PeakRanges: (float * float) list
      NowRatio: float
      IsAllDayOffPeak: bool }

module Domain =

    let private maxSearchDays = 400

    let policyTimeZone (policy: PeakPolicy) =
        match policy.Timezone with
        | "UTC" -> TimeZoneInfo.Utc
        | "Asia/Shanghai" ->
            try
                TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai")
            with :? TimeZoneNotFoundException ->
                TimeZoneInfo.FindSystemTimeZoneById("China Standard Time")
        | timezone -> invalidArg "policy" $"unsupported policy timezone: %s{timezone}"

    let private isWeekend (date: DateTime) =
        date.DayOfWeek = DayOfWeek.Saturday || date.DayOfWeek = DayOfWeek.Sunday

    let private formatIsoDate (localDate: DateTime) =
        localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)

    let private isHoliday (policy: PeakPolicy) (localDate: DateTime) =
        match policy.HolidayCalendar with
        | None -> false
        | Some calendar ->
            let date = formatIsoDate localDate
            calendar.ExcludedDates |> List.contains date

    /// 检查给定时刻在策略时区下的日期是否处于假日日历覆盖范围内
    let isCalendarCovered (policy: PeakPolicy) (instant: DateTimeOffset) : bool =
        match policy.HolidayCalendar with
        | None -> true
        | Some calendar ->
            let local = TimeZoneInfo.ConvertTime(instant, policyTimeZone policy)
            let date = formatIsoDate local.DateTime
            date >= calendar.CoveredFrom && date <= calendar.CoveredThrough

    let private isPeakDay (policy: PeakPolicy) (localDate: DateTime) =
        (not policy.WeekdaysOnly || not (isWeekend localDate))
        && not (isHoliday policy localDate)

    let toPolicyTime (policy: PeakPolicy) (instant: DateTimeOffset) =
        TimeZoneInfo.ConvertTime(instant, policyTimeZone policy)

    /// 绝对时刻 + 峰谷策略 -> 当前计费时段。
    /// 若假日日历超出覆盖范围，自动回退为工作日 + 高峰窗口判定（周末按谷价）。
    let periodOf (policy: PeakPolicy) (instant: DateTimeOffset) : Period =
        let local = toPolicyTime policy instant

        if not (isPeakDay policy local.DateTime) then
            OffPeak
        else
            let mins = local.Hour * 60 + local.Minute

            policy.Windows
            |> List.exists (fun w -> mins >= PricingSchema.parseHHmm w.Start && mins < PricingSchema.parseHHmm w.End)
            |> function
                | true -> Peak
                | false -> OffPeak

    let private localBoundaryToUtc (timezone: TimeZoneInfo) (date: DateTime) (minute: int) =
        let local =
            DateTime.SpecifyKind(date.Date.AddMinutes(float minute), DateTimeKind.Unspecified)

        DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, timezone), TimeSpan.Zero)

    let private boundariesOfDay (timezone: TimeZoneInfo) (policy: PeakPolicy) (date: DateTime) =
        policy.Windows
        |> List.collect (fun w ->
            [ localBoundaryToUtc timezone date (PricingSchema.parseHHmm w.Start), Peak
              localBoundaryToUtc timezone date (PricingSchema.parseHHmm w.End), OffPeak ])
        |> List.sortBy fst

    /// 绝对时刻 + 峰谷策略 -> 下一次切换的 UTC 绝对时刻与切换后的时段。
    /// 跳过周末和已标注节假日；超出假日日历覆盖范围时按工作日规则继续推算。
    let nextSwitch (policy: PeakPolicy) (instant: DateTimeOffset) : (Period * DateTimeOffset) option =
        let timezone = policyTimeZone policy
        let utcNow = instant.ToUniversalTime()
        let localNow = TimeZoneInfo.ConvertTime(instant, timezone)

        let rec loop (date: DateTime) (daysSearched: int) =
            if daysSearched > maxSearchDays then
                None
            elif isPeakDay policy date then
                match boundariesOfDay timezone policy date |> List.tryFind (fun (t, _) -> t > utcNow) with
                | Some(t, p) -> Some(p, t)
                | None -> loop (date.AddDays 1.0) (daysSearched + 1)
            else
                loop (date.AddDays 1.0) (daysSearched + 1)

        loop localNow.Date 0

    /// 绝对时刻 + 峰谷策略 -> 当前时段开始时的 UTC 绝对时刻与进入的时段。
    let previousSwitch (policy: PeakPolicy) (instant: DateTimeOffset) : (Period * DateTimeOffset) option =
        let timezone = policyTimeZone policy
        let utcNow = instant.ToUniversalTime()
        let localNow = TimeZoneInfo.ConvertTime(instant, timezone)

        let rec loop (date: DateTime) (daysSearched: int) =
            if daysSearched > maxSearchDays then
                None
            elif isPeakDay policy date then
                match
                    boundariesOfDay timezone policy date
                    |> List.filter (fun (t, _) -> t <= utcNow)
                    |> List.tryLast
                with
                | Some(t, p) -> Some(p, t)
                | None -> loop (date.AddDays -1.0) (daysSearched + 1)
            else
                loop (date.AddDays -1.0) (daysSearched + 1)

        loop localNow.Date 0

    let private chineseDayOfWeek (day: DayOfWeek) =
        match day with
        | DayOfWeek.Monday -> "周一"
        | DayOfWeek.Tuesday -> "周二"
        | DayOfWeek.Wednesday -> "周三"
        | DayOfWeek.Thursday -> "周四"
        | DayOfWeek.Friday -> "周五"
        | DayOfWeek.Saturday -> "周六"
        | DayOfWeek.Sunday -> "周日"
        | _ -> ""

    let private formatBoundaryLabel
        (timezone: TimeZoneInfo)
        (nowLocal: DateTimeOffset)
        (targetUtc: DateTimeOffset)
        (period: Period)
        =
        let targetLocal = TimeZoneInfo.ConvertTime(targetUtc, timezone)
        let hhmm = targetLocal.ToString("HH:mm", CultureInfo.InvariantCulture)

        if targetLocal.Date = nowLocal.Date then
            let suffix =
                match period with
                | Peak -> "峰始"
                | OffPeak -> "谷始"

            $"{hhmm} {suffix}"
        elif abs (targetLocal.Date - nowLocal.Date).TotalDays <= 6.0 then
            $"{chineseDayOfWeek targetLocal.DayOfWeek} {hhmm}"
        else
            let mmdd = targetLocal.ToString("MM/dd", CultureInfo.InvariantCulture)
            $"{mmdd} {hhmm}"

    /// 计算当前时段的进度条数据（起止时间、标签、已过比例、剩余时间）
    let segmentProgress (policy: PeakPolicy) (instant: DateTimeOffset) : SegmentProgress option =
        let timezone = policyTimeZone policy
        let utcNow = instant.ToUniversalTime()
        let localNow = TimeZoneInfo.ConvertTime(instant, timezone)

        match previousSwitch policy instant, nextSwitch policy instant with
        | Some(startPeriod, startAt), Some(nextPeriod, endAt) ->
            let totalSeconds = (endAt - startAt).TotalSeconds

            let ratio =
                if totalSeconds <= 0.0 then
                    0.0
                else
                    (utcNow - startAt).TotalSeconds / totalSeconds |> max 0.0 |> min 1.0

            let percent = int (Math.Round(ratio * 100.0, MidpointRounding.AwayFromZero))
            let remaining = if endAt > utcNow then endAt - utcNow else TimeSpan.Zero

            Some
                { StartAt = startAt
                  EndAt = endAt
                  StartLabel = formatBoundaryLabel timezone localNow startAt startPeriod
                  EndLabel = formatBoundaryLabel timezone localNow endAt nextPeriod
                  ElapsedRatio = ratio
                  ElapsedPercent = percent
                  Remaining = remaining
                  NextPeriod = nextPeriod }
        | _ -> None

    /// 计算当天 24 小时峰谷时间轴的高峰区间与当前指针位置
    let dayTimeline (policy: PeakPolicy) (instant: DateTimeOffset) : DayTimeline =
        let localNow = toPolicyTime policy instant
        let allDayOffPeak = not (isPeakDay policy localNow.DateTime)

        let peakRanges =
            if allDayOffPeak then
                []
            else
                policy.Windows
                |> List.map (fun w ->
                    let startRatio =
                        float (PricingSchema.parseHHmm w.Start) / 1440.0 |> max 0.0 |> min 1.0

                    let endRatio = float (PricingSchema.parseHHmm w.End) / 1440.0 |> max 0.0 |> min 1.0
                    startRatio, endRatio)
                |> List.sortBy fst

        let nowMinutes =
            float localNow.Hour * 60.0
            + float localNow.Minute
            + float localNow.Second / 60.0

        let nowRatio = nowMinutes / 1440.0 |> max 0.0 |> min 1.0

        { PeakRanges = peakRanges
          NowRatio = nowRatio
          IsAllDayOffPeak = allDayOffPeak }

    let periodEmoji (p: Period) =
        match p with
        | Peak -> "😈"
        | OffPeak -> "😊"

    let periodLabel (p: Period) =
        match p with
        | Peak -> "峰"
        | OffPeak -> "谷"

    let personaName (p: Period) =
        match p with
        | Peak -> "梁文峰"
        | OffPeak -> "梁文谷"

    let pricesOf (p: Period) (m: ModelPrices) =
        match p with
        | Peak -> m.Peak
        | OffPeak -> m.OffPeak

    let fmtPrice (d: decimal) : string =
        d.ToString("0.00", CultureInfo.InvariantCulture)

    /// 剩余时间 -> "1h23m" / "45m"（分钟粒度，不足 1 小时只显示分钟）
    let formatCountdown (ts: TimeSpan) : string =
        let total = max 0 (int ts.TotalMinutes)
        let h, m = total / 60, total % 60
        if h = 0 then $"%d{m}m" else $"%d{h}h%02d{m}m"

    /// 倒计时段: "距谷还有 1h23m"
    let private countdownPart (p: Period) (remaining: TimeSpan) : string =
        let nextLabel =
            match p with
            | Peak -> "谷"
            | OffPeak -> "峰"

        $"距%s{nextLabel}还有 %s{formatCountdown remaining}"

    /// 状态行: "😈 峰 · 距谷还有 1h23m"
    let statusLine (p: Period) (remaining: TimeSpan) : string =
        $"%s{periodEmoji p} %s{periodLabel p} · %s{countdownPart p remaining}"

    let statusLineWithoutSwitch (p: Period) : string =
        $"%s{periodEmoji p} %s{periodLabel p} · 下次切换待更新"

    /// 模型输入价格行: "Flash 输入 未命中¥3.00 命中¥0.10"
    let inputLine (p: Period) (m: ModelPrices) : string =
        let pr = pricesOf p m
        $"%s{m.DisplayName} 输入 未命中¥%s{fmtPrice pr.InputCacheMiss} 命中¥%s{fmtPrice pr.InputCacheHit}"

    /// Tooltip 单行: 梁文"峰"😈 |  距谷还有 1h23m | Flash输出¥9.00 Pro输出¥27.00 /M
    let tooltip (p: Period) (remaining: TimeSpan) (models: ModelPrices list) : string =
        let pricePart =
            models
            |> List.map (fun m -> $"%s{m.DisplayName}输出¥%s{fmtPrice (pricesOf p m).Output}")
            |> String.concat " "

        $"梁文\u201C{periodLabel p}\u201D{periodEmoji p} |  {countdownPart p remaining} | {pricePart} /M"

    let tooltipWithoutSwitch (p: Period) (models: ModelPrices list) : string =
        let pricePart =
            models
            |> List.map (fun m -> $"%s{m.DisplayName}输出¥%s{fmtPrice (pricesOf p m).Output}")
            |> String.concat " "

        $"梁文\u201C{periodLabel p}\u201D{periodEmoji p} |  下次切换待更新 | {pricePart} /M"
