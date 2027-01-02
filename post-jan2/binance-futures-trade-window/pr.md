## What and why

Closes #ISSUE

Binance futures refuse an `aggTrades` request whose start and end are an hour or more apart, so a longer trade history request failed with no trades. On futures with `UseAggTrades`, a window with both ends is now read in spans of just under an hour, oldest first. The walk stops once a page comes back full or the request's limit is reached, so no trades are skipped in between. Spot and requests without both ends are unchanged.

## Tests

Theory `BinanceRecordedTests.A_trade_window_of_an_hour_or_more_is_asked_for_in_spans_the_venue_accepts` (USD-M, COIN-M, USD-M with a limit, and spot as a control).

On main:

```text
(type: UsdMFutures, limit: null, expected: 4, requests: 3)
Assert.Null() Failure: Value is not null
Expected: null
Actual:   "window of one hour or more refused"
(and the same for the COIN-M and limited cases)
```

With the fix, the whole test project: `tests/Bytex.Adapters.Tests`: passed 3002, failed 0, skipped 5 (live). Linux, .NET 10.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
