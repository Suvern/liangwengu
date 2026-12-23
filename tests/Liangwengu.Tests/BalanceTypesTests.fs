module Liangwengu.Tests.BalanceTypesTests

open Liangwengu
open Xunit

[<Fact>]
let ``maskApiKey 仅保留前缀与后四位`` () =
    Assert.Equal("sk-••••••3f9a", BalanceTypes.maskApiKey "sk-1234567890abcdef3f9a")
    Assert.Equal("••••ef", BalanceTypes.maskApiKey "abcdef")
    Assert.Equal("", BalanceTypes.maskApiKey "   ")

[<Fact>]
let ``keyFingerprint 确定且不包含原文`` () =
    let key = "sk-super-secret-value-1234"
    let fp1 = BalanceTypes.keyFingerprint key
    let fp2 = BalanceTypes.keyFingerprint $"  {key}  "
    Assert.Equal(fp1, fp2)
    Assert.Equal(16, fp1.Length)
    Assert.DoesNotContain("secret", fp1)

[<Fact>]
let ``sortBalances 优先排列首选币种`` () =
    let items =
        [ { Currency = "USD"
            TotalBalance = 10m
            GrantedBalance = 0m
            ToppedUpBalance = 10m }
          { Currency = "CNY"
            TotalBalance = 110m
            GrantedBalance = 10m
            ToppedUpBalance = 100m } ]

    let sorted = BalanceTypes.sortBalances "CNY" items
    Assert.Equal("CNY", sorted[0].Currency)
    Assert.Equal("USD", sorted[1].Currency)
