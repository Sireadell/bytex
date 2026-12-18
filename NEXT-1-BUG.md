# 1 more ByteX bug ready to post (draft)

On its own branch in your fork, cut from BYTEX-TRADE/bytex main a0e400c. The commit message says 'Fixes #ISSUE' until the issue number exists.

---

## midnight-bar-day

Branch: https://github.com/Sireadell/bytex/tree/sireadell-midnight-bar-day

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-midnight-bar-day?expand=1

### Issue

TITLE: Daily returns put a bar stamped at midnight into the next day, so each day closes a bar early and a run gets an extra one-bar day

**What happens**

`BacktestResult.DailyReturns` (src/Bytex.Backtest/Results.cs:478 on a0e400c) groups equity points by `DateOnly.FromDateTime(p.Timestamp.ToDateTimeUtc())`. Bars in the engine are stamped at their close (`MarketDataServiceConfig.TimeBarsTimestampOnClose` defaults to true, and the venue histories restamp at close), so the point stamped `2025-01-02T00:00Z` is the last bar of 1 January. Keyed by its own date it lands in 2 January. Every day's "close" is then the bar before its last one, and a run whose data ends at midnight gets an extra day holding one bar. Sharpe and Sortino are computed over that extra, very short "day" as if it were a full day.

**Expected vs actual**

Perp, no fees, minute bars: flat bar at 00:01 (close 100), buy 1 at 100, bars stamped 2 Jan 00:00 (close 110), 2 Jan 00:01 (close 104), 3 Jan 00:00 (close 101).
Two trading days. 1 Jan closes at 100 010, 2 Jan at 100 001:
r = [10/100 000, -9/100 010]; Sharpe = mean / sample std * sqrt(252) = 0.591348.
Actual series is three returns [0, 4/100 000, -3/100 004] (1 Jan closes at its first bar, 3 Jan is a one-minute day): Sharpe 1.506947. Sortino is off the same way.

**Test**

`BacktestStatisticsTests.A_bar_that_closes_at_midnight_ends_the_day_it_traded_in` in tests/Bytex.Backtest.Tests/BacktestStatisticsTests.cs:

```text
  Failed Bytex.Backtest.Tests.BacktestStatisticsTests.A_bar_that_closes_at_midnight_ends_the_day_it_traded_in
   Assert.Equal() Failure: Values are not within 6 decimal places
Expected: 0.59134799999999998 (rounded from 0.59134767288469792)
Actual:   1.506947 (rounded from 1.5069468446658576)
```

### PR

## What and why

`BacktestResult.DailyReturns` keyed each equity point by the UTC date of its own stamp. Bars are stamped at their close, so the bar stamped 00:00 is the last bar of the day before; it was counted in the next day. Each day then closed one bar early, and a run whose data ends at midnight got an extra day with a single bar in it, which changed Sharpe and Sortino.

A day now runs up to and including its midnight: points are keyed by the date of the instant just before their stamp. The docs line on daily returns says so.

Closes #ISSUE

## Tests

- New `BacktestStatisticsTests.A_bar_that_closes_at_midnight_ends_the_day_it_traded_in` (tests/Bytex.Backtest.Tests/BacktestStatisticsTests.cs): two days of close-stamped bars, Sharpe and Sortino checked against the two daily returns worked out by hand. Without the fix it gets three returns (Sharpe 1.507 instead of 0.591).
- `dotnet test tests/Bytex.Backtest.Tests` passes (729).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
