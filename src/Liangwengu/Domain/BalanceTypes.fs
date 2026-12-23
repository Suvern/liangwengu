namespace Liangwengu

open System
open System.Globalization
open System.Security.Cryptography
open System.Text

type BalanceCurrencyInfo =
    { Currency: string
      TotalBalance: decimal
      GrantedBalance: decimal
      ToppedUpBalance: decimal }

type BalanceSnapshot =
    { IsAvailable: bool
      Balances: BalanceCurrencyInfo list
      FetchedAt: DateTimeOffset
      KeyFingerprint: string }

type BalanceError =
    | Unauthorized
    | Forbidden
    | RateLimited
    | ServerError of statusCode: int
    | NetworkError of detail: string
    | Timeout
    | Cancelled
    | InvalidResponse of detail: string

module BalanceTypes =

    /// 脱敏展示 API Key（不暴露完整明文）
    let maskApiKey (apiKey: string) : string =
        let trimmed = if isNull apiKey then "" else apiKey.Trim()

        if trimmed.Length >= 10 then
            let prefix =
                if trimmed.StartsWith("sk-", StringComparison.OrdinalIgnoreCase) then
                    "sk-"
                else
                    trimmed.Substring(0, 3)

            let suffix = trimmed.Substring(trimmed.Length - 4)
            $"{prefix}••••••{suffix}"
        elif trimmed.Length > 2 then
            $"••••{trimmed.Substring(trimmed.Length - 2)}"
        elif trimmed.Length > 0 then
            "••••"
        else
            ""

    /// 生成 API Key 的不可逆 SHA-256 指纹前缀，用于校验本地余额缓存是否属于当前 Key
    let keyFingerprint (apiKey: string) : string =
        let trimmed = if isNull apiKey then "" else apiKey.Trim()
        let bytes = Encoding.UTF8.GetBytes(trimmed)
        let hash = SHA256.HashData(bytes)
        Convert.ToHexString(hash).ToLowerInvariant().Substring(0, 16)

    let currencySymbol (currency: string) =
        match currency.ToUpperInvariant() with
        | "CNY" -> "¥"
        | "USD" -> "$"
        | _ -> ""

    let formatAmount (amount: decimal) =
        amount.ToString("0.00", CultureInfo.InvariantCulture)

    /// 优先将首选币种（如 CNY）排在第一项
    let sortBalances (preferredCurrency: string) (items: BalanceCurrencyInfo list) =
        items
        |> List.sortBy (fun item ->
            if String.Equals(item.Currency, preferredCurrency, StringComparison.OrdinalIgnoreCase) then
                0, item.Currency
            else
                1, item.Currency)

    let formatError (error: BalanceError) =
        match error with
        | Unauthorized -> "API Key 无效或已失效 (401)"
        | Forbidden -> "无权访问余额接口 (403)"
        | RateLimited -> "请求过于频繁，请稍后重试 (429)"
        | ServerError code -> $"官方接口异常 ({code})"
        | Timeout -> "请求超时，请检查网络后重试"
        | Cancelled -> "请求已取消"
        | NetworkError _ -> "网络不可用，请稍后重试"
        | InvalidResponse _ -> "余额返回格式异常"
