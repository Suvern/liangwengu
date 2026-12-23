namespace Liangwengu

open System

type PricingSource =
    | Bundled
    | LocalCache
    | Remote

type BalanceViewState =
    | AwaitingQuery
    | ReadingKey
    | KeyReadFailed
    | Unconfigured
    | Loading of keyMask: string * cached: BalanceSnapshot option
    | Loaded of keyMask: string * snapshot: BalanceSnapshot
    | Failed of keyMask: string * error: BalanceError * cached: BalanceSnapshot option

type PanelState =
    { Period: Period
      PersonaName: string
      BadgeText: string
      SubtitleText: string
      CountdownLabel: string
      CountdownValue: string
      Progress: SegmentProgress option
      Timeline: DayTimeline
      Currency: string
      Models: ModelPrices list
      Rules: PricingRuleExplanation
      CalendarOutdated: bool
      Source: PricingSource
      LastSyncAt: DateTimeOffset option
      IsRefreshingPricing: bool
      PricingError: string option
      Balance: BalanceViewState
      AutostartEnabled: bool
      SwitchNotifyEnabled: bool }

module PanelState =

    let sourceLabel (source: PricingSource) =
        match source with
        | Remote -> "远端"
        | LocalCache -> "缓存"
        | Bundled -> "内置"

    let build
        (snapshot: PricingSnapshot)
        (instant: DateTimeOffset)
        (source: PricingSource)
        (lastSyncAt: DateTimeOffset option)
        (isRefreshingPricing: bool)
        (pricingError: string option)
        (balance: BalanceViewState)
        (autostartEnabled: bool)
        (switchNotifyEnabled: bool)
        : PanelState =
        let policy = snapshot.PeakPolicy
        let period = Domain.periodOf policy instant
        let localNow = Domain.toPolicyTime policy instant

        let localTimeText =
            localNow.ToString("HH:mm", Globalization.CultureInfo.InvariantCulture)

        let progress = Domain.segmentProgress policy instant
        let timeline = Domain.dayTimeline policy instant
        let rules = PricingRulesExplainer.explain snapshot

        let badgeText, subtitleText, countdownLabel =
            match period with
            | Peak -> "峰价", $"标准费率 · {localTimeText}", "距空闲还有"
            | OffPeak -> "谷价", $"优惠费率 · {localTimeText}", "距高峰还有"

        let countdownValue =
            match progress with
            | Some p -> Domain.formatCountdown p.Remaining
            | None -> "--"

        { Period = period
          PersonaName = Domain.personaName period
          BadgeText = badgeText
          SubtitleText = subtitleText
          CountdownLabel = countdownLabel
          CountdownValue = countdownValue
          Progress = progress
          Timeline = timeline
          Currency = snapshot.Currency
          Models = snapshot.Models
          Rules = rules
          CalendarOutdated = not (Domain.isCalendarCovered policy instant)
          Source = source
          LastSyncAt = lastSyncAt
          IsRefreshingPricing = isRefreshingPricing
          PricingError = pricingError
          Balance = balance
          AutostartEnabled = autostartEnabled
          SwitchNotifyEnabled = switchNotifyEnabled }
