# 1 more ByteX bug ready to post (round 62, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 26). Impact: MEDIUM. Rests on Bitget's demo trading REST docs (paptrading: 1 header); not tried with a demo key.

---

## bitget-demo-paptrading

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-demo-paptrading

### Issue

TITLE: Bitget demo trading (TradingMode Demo) never sends the paptrading: 1 header, so signed requests go to the real account

**What happens**

With `tradingMode: Demo`, `BitgetHttp` switches the product type to `SUSDT-FUTURES` / `SUSDC-FUTURES` (`BitgetVenue.Market`, `src/Bytex.Adapters.Bitget/BitgetCommon.cs:374`), but `BitgetHttp.SendAsync` (`BitgetCommon.cs:685-705`) only adds the ACCESS-* headers, `locale` and the broker header. Nothing sends `paptrading`.

Bitget's demo trading REST guide says a demo request needs a demo API key **and** the header `paptrading: 1`. Without that header, a demo key's signed requests (balances, positions, place/cancel/modify order, leverage, fill and order reports) are sent as requests for the real account. `docs/integrations/bitget.md` (item 11) notes that placing a demo order was never measured, and the S prefix is the only demo setting the adapter applies.

**Expected vs actual**

- Expected: a demo client's requests carry `paptrading: 1`, and a live client's requests don't.
- Actual: no request carries it.

**Test**

`BitgetExecutionClientTests.Demo_requests_carry_the_paptrading_header_and_live_requests_do_not` (tests/Bytex.Adapters.Tests/Bitget/BitgetExecutionClientTests.cs) builds a `BitgetHttp` for USDT futures in each mode against the loopback server and makes one signed `GET /api/v2/mix/account/accounts`.

On main 1aa9c57:

```text
  Failed Bytex.Adapters.Tests.Bitget.BitgetExecutionClientTests.Demo_requests_carry_the_paptrading_header_and_live_requests_do_not(mode: Demo, expected: "1") [67 ms]
  Error Message:
   Assert.Equal() Failure: Strings differ
Expected: "1"
Actual:   null
```

The Live case passes on main.

Related but different: OKX's demo header `x-simulated-trading` is already sent on every request (`OkxHttp.SendOnceAsync`). This report is about Bitget only.

### PR

## What and why

Closes #ISSUE

Bitget's demo trading REST guide says requests for the demo account need a demo API key and the header `paptrading: 1`. `BitgetHttp` only switched the product type to the S-prefixed demo one (`SUSDT-FUTURES`, `SUSDC-FUTURES`) and never sent the header, so a demo client's signed requests went out as requests for the real account.

`BitgetHttp.SendAsync` now adds `paptrading: 1` to every request when `TradingMode` is `Demo`. Live requests are unchanged. The header name is an `internal` constant, so the public API surface doesn't change. `docs/integrations/bitget.md` gets one line about the header.

## Tests

`BitgetExecutionClientTests.Demo_requests_carry_the_paptrading_header_and_live_requests_do_not`: a signed `GET /api/v2/mix/account/accounts` from a demo `BitgetHttp` carries `paptrading: 1`, and the live one carries no such header. The Demo case fails on main (`Expected: "1"`, `Actual: null`). The whole `Bytex.Adapters.Tests` project passes: 2511 passed, 5 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
