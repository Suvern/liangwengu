namespace Liangwengu

open System
open System.Globalization
open System.Net
open System.Net.Http
open System.Net.Http.Headers
open System.Text.Json
open System.Threading
open System.Threading.Tasks

module BalanceClient =

    [<Literal>]
    let EndpointUrl = "https://api.deepseek.com/user/balance"

    /// 余额专用 HttpClient（绝不与 GitHub 拉取共享，也不挂载默认 Authorization 头）
    let private defaultHttp = lazy new HttpClient(Timeout = TimeSpan.FromSeconds 10.0)

    let private tryReadString (el: JsonElement) (name: string) =
        let mutable prop = Unchecked.defaultof<JsonElement>

        if el.TryGetProperty(name, &prop) && prop.ValueKind = JsonValueKind.String then
            match prop.GetString() with
            | null -> None
            | s -> Some s
        else
            None

    let private tryParseDecimalString (el: JsonElement) (name: string) =
        match tryReadString el name with
        | None -> None
        | Some raw ->
            match Decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture) with
            | true, value -> Some value
            | _ -> None

    let parseResponse
        (json: string)
        (fingerprint: string)
        (fetchedAt: DateTimeOffset)
        : Result<BalanceSnapshot, BalanceError> =
        try
            use doc = JsonDocument.Parse(json)
            let root = doc.RootElement

            if root.ValueKind <> JsonValueKind.Object then
                Error(InvalidResponse "root is not an object")
            else
                let mutable availEl = Unchecked.defaultof<JsonElement>
                let mutable infosEl = Unchecked.defaultof<JsonElement>

                if
                    not (root.TryGetProperty("is_available", &availEl))
                    || (availEl.ValueKind <> JsonValueKind.True
                        && availEl.ValueKind <> JsonValueKind.False)
                then
                    Error(InvalidResponse "missing is_available")
                elif
                    not (root.TryGetProperty("balance_infos", &infosEl))
                    || infosEl.ValueKind <> JsonValueKind.Array
                then
                    Error(InvalidResponse "missing balance_infos")
                else
                    let isAvailable = availEl.GetBoolean()

                    let parsedItems =
                        infosEl.EnumerateArray()
                        |> Seq.map (fun item ->
                            match
                                tryReadString item "currency",
                                tryParseDecimalString item "total_balance",
                                tryParseDecimalString item "granted_balance",
                                tryParseDecimalString item "topped_up_balance"
                            with
                            | Some currency, Some total, Some granted, Some toppedUp when
                                not (String.IsNullOrWhiteSpace(currency))
                                ->
                                Ok
                                    { Currency = currency.Trim().ToUpperInvariant()
                                      TotalBalance = total
                                      GrantedBalance = granted
                                      ToppedUpBalance = toppedUp }
                            | _ -> Error(InvalidResponse "invalid balance_infos entry"))
                        |> Seq.toList

                    match
                        parsedItems
                        |> List.tryPick (function
                            | Error e -> Some e
                            | Ok _ -> None)
                    with
                    | Some err -> Error err
                    | None ->
                        let balances =
                            parsedItems
                            |> List.choose (function
                                | Ok item -> Some item
                                | Error _ -> None)

                        Ok
                            { IsAvailable = isAvailable
                              Balances = balances
                              FetchedAt = fetchedAt
                              KeyFingerprint = fingerprint }
        with ex ->
            Error(InvalidResponse ex.Message)

    let fetchWithClient
        (http: HttpClient)
        (apiKey: string)
        (now: DateTimeOffset)
        (ct: CancellationToken)
        : Task<Result<BalanceSnapshot, BalanceError>> =
        task {
            let trimmedKey = if isNull apiKey then "" else apiKey.Trim()

            if String.IsNullOrWhiteSpace(trimmedKey) then
                return Error Unauthorized
            else
                let fingerprint = BalanceTypes.keyFingerprint trimmedKey

                try
                    use req = new HttpRequestMessage(HttpMethod.Get, EndpointUrl)
                    req.Headers.Authorization <- AuthenticationHeaderValue("Bearer", trimmedKey)
                    req.Headers.Accept.Add(MediaTypeWithQualityHeaderValue("application/json"))

                    use! resp = http.SendAsync(req, ct)

                    match resp.StatusCode with
                    | HttpStatusCode.OK ->
                        let! body = resp.Content.ReadAsStringAsync(ct)
                        return parseResponse body fingerprint now
                    | HttpStatusCode.Unauthorized -> return Error Unauthorized
                    | HttpStatusCode.Forbidden -> return Error Forbidden
                    | HttpStatusCode.TooManyRequests -> return Error RateLimited
                    | code when int code >= 500 -> return Error(ServerError(int code))
                    | code -> return Error(InvalidResponse $"HTTP {int code}")
                with
                | :? OperationCanceledException when ct.IsCancellationRequested -> return Error BalanceError.Cancelled
                | :? OperationCanceledException -> return Error BalanceError.Timeout
                | :? HttpRequestException as ex -> return Error(NetworkError ex.Message)
                | ex -> return Error(NetworkError ex.Message)
        }

    let fetch (apiKey: string) (ct: CancellationToken) =
        fetchWithClient defaultHttp.Value apiKey DateTimeOffset.UtcNow ct
