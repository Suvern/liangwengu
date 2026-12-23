module Liangwengu.Tests.BalanceClientTests

open System
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Liangwengu
open Xunit

type private StubHandler(respond: HttpRequestMessage -> Task<HttpResponseMessage>) =
    inherit HttpMessageHandler()
    member val LastRequest: HttpRequestMessage option = None with get, set
    member val LastAuthHeader: string option = None with get, set

    override this.SendAsync(request: HttpRequestMessage, _ct: CancellationToken) =
        this.LastRequest <- Some request

        this.LastAuthHeader <-
            if isNull request.Headers.Authorization then
                None
            else
                Some(request.Headers.Authorization.ToString())

        respond request

let private makeClient (handler: HttpMessageHandler) =
    new HttpClient(handler, Timeout = TimeSpan.FromSeconds 5.0)

[<Fact>]
let ``fetchWithClient 200 正确解析单币种余额与 Bearer 头`` () =
    task {
        let json =
            """{"is_available":true,"balance_infos":[{"currency":"CNY","total_balance":"110.00","granted_balance":"10.00","topped_up_balance":"100.00"}]}"""

        use handler =
            new StubHandler(fun _ ->
                let resp = new HttpResponseMessage(HttpStatusCode.OK)
                resp.Content <- new StringContent(json, Encoding.UTF8, "application/json")
                Task.FromResult resp)

        use client = makeClient handler
        let now = DateTimeOffset(2026, 8, 18, 5, 0, 0, TimeSpan.Zero)
        let! result = BalanceClient.fetchWithClient client "sk-test-key-123456" now CancellationToken.None

        Assert.Equal(Some "Bearer sk-test-key-123456", handler.LastAuthHeader)
        Assert.Equal(Some(Uri BalanceClient.EndpointUrl), handler.LastRequest |> Option.map (fun r -> r.RequestUri))

        match result with
        | Ok snap ->
            Assert.True(snap.IsAvailable)
            Assert.Equal(now, snap.FetchedAt)
            Assert.Single(snap.Balances) |> ignore
            Assert.Equal("CNY", snap.Balances[0].Currency)
            Assert.Equal(110.00m, snap.Balances[0].TotalBalance)
            Assert.Equal(10.00m, snap.Balances[0].GrantedBalance)
            Assert.Equal(100.00m, snap.Balances[0].ToppedUpBalance)
        | Error err -> failwith $"Expected Ok, got Error: {err}"
    }

[<Fact>]
let ``fetchWithClient 401 映射为 Unauthorized`` () =
    task {
        use handler =
            new StubHandler(fun _ -> Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)))

        use client = makeClient handler
        let! result = BalanceClient.fetchWithClient client "sk-bad" DateTimeOffset.UtcNow CancellationToken.None
        Assert.Equal(Error Unauthorized, result)
    }

[<Fact>]
let ``fetchWithClient 429 映射为 RateLimited`` () =
    task {
        use handler =
            new StubHandler(fun _ -> Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)))

        use client = makeClient handler
        let! result = BalanceClient.fetchWithClient client "sk-rate" DateTimeOffset.UtcNow CancellationToken.None
        Assert.Equal(Error RateLimited, result)
    }

[<Fact>]
let ``fetchWithClient 非法 JSON 返回 InvalidResponse`` () =
    task {
        use handler =
            new StubHandler(fun _ ->
                let resp = new HttpResponseMessage(HttpStatusCode.OK)
                resp.Content <- new StringContent("""{"oops":true}""", Encoding.UTF8, "application/json")
                Task.FromResult resp)

        use client = makeClient handler
        let! result = BalanceClient.fetchWithClient client "sk-ok" DateTimeOffset.UtcNow CancellationToken.None

        match result with
        | Error(InvalidResponse _) -> ()
        | other -> failwith $"Expected InvalidResponse, got {other}"
    }

[<Fact>]
let ``fetchWithClient 外部取消返回 Cancelled`` () =
    task {
        use cts = new CancellationTokenSource()
        cts.Cancel()

        use handler =
            new StubHandler(fun _ -> Task.FromCanceled<HttpResponseMessage>(cts.Token))

        use client = makeClient handler
        let! result = BalanceClient.fetchWithClient client "sk-ok" DateTimeOffset.UtcNow cts.Token
        Assert.Equal(Error Cancelled, result)
    }

[<Fact>]
let ``fetchWithClient 请求超时返回 Timeout`` () =
    task {
        use handler =
            new StubHandler(fun _ -> Task.FromException<HttpResponseMessage>(TaskCanceledException("timeout")))

        use client = makeClient handler
        let! result = BalanceClient.fetchWithClient client "sk-ok" DateTimeOffset.UtcNow CancellationToken.None
        Assert.Equal(Error Timeout, result)
    }
