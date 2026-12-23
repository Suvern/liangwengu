namespace Liangwengu.Application

open System
open Liangwengu

/// 峰谷切换通知去重器：仅对自然时间推进导致的切换发一次通知
module SwitchNotifier =

    type State = { LastPeriod: Period option }

    let initial = { LastPeriod = None }

    let private notificationText (nextPeriod: Period) (snapshot: PricingSnapshot) =
        let modelPriceSummary =
            snapshot.Models
            |> List.map (fun m ->
                let price = Domain.pricesOf nextPeriod m
                $"{m.DisplayName} 输出 ¥{Domain.fmtPrice price.Output}/M")
            |> String.concat " · "

        match nextPeriod with
        | Peak -> "梁文峰上线 · 进入高峰时段", modelPriceSummary
        | OffPeak -> "梁文谷上线 · 进入空闲时段", modelPriceSummary

    /// 当 snapshot 刷新或启动初始化时调用：只同步基准状态，不补发通知
    let syncWithoutNotify (period: Period) : State = { LastPeriod = Some period }

    /// 按自然时钟推进检查是否需要发送通知
    let evaluate
        (enabled: bool)
        (snapshot: PricingSnapshot)
        (period: Period)
        (state: State)
        : State * (string * string) option =
        match state.LastPeriod with
        | None -> { LastPeriod = Some period }, None
        | Some prev when prev = period -> state, None
        | Some _ ->
            let nextState = { LastPeriod = Some period }

            if enabled then
                nextState, Some(notificationText period snapshot)
            else
                nextState, None
