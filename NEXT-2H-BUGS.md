# 2 more ByteX bugs ready to post (round 18, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 21). cancelled-timer-same-instant edits RuntimeModule.cs like Sireadell's #3043, so whichever merges second needs a small rebase.

---

## cancelled-timer-same-instant

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cancelled-timer-same-instant

### Issue

TITLE: A timer cancelled or moved by an earlier handler at the same instant still fires

On 1.0.1 (`1aa9c57`), `TestClock.AdvanceTime` (src/Bytex.Core/Timing/Clocks.cs:209) pops every event due at an instant and returns them. `BacktestEngine.Advance` (src/Bytex.Backtest/BacktestEngine.cs:461-473) then runs them one by one. The same happens live, where `LiveClock.Fire` queues the event to the runtime thread. If an earlier handler calls `CancelTimer`, or re-sets a timer that is already in that list, the old event still runs. `RuntimeModule.HandleTimer` (src/Bytex.Core/Trading/RuntimeModule.cs:793-807) runs the callback without checking that the registration it came from is still in force.

Example: a strategy has a minute timer and an "exit" alert, both due at 00:01:00. The minute handler cancels or postpones "exit", but the exit callback runs anyway and flattens the position or cancels the order. When the alert was moved, it fires twice: once at the old time and once at the new one.

Expected (per `CancelTimer` and `SetTimeAlert` replacing a timer by name): a cancelled alert does not run, and a moved alert runs only at its new time.

Tests in tests/Bytex.Core.Tests/Trading/RuntimeModuleTests.cs:
- `Alert_cancelled_by_an_earlier_handler_at_the_same_instant_does_not_run`
- `Alert_moved_later_by_an_earlier_handler_at_the_same_instant_runs_once_at_its_new_time`

```text
Failed Bytex.Core.Tests.Trading.RuntimeModuleTests.Alert_cancelled_by_an_earlier_handler_at_the_same_instant_does_not_run
  Assert.Equal() Failure: Collections differ
  Expected: ["check"]
  Actual:   ["check", "exit"]
Failed Bytex.Core.Tests.Trading.RuntimeModuleTests.Alert_moved_later_by_an_earlier_handler_at_the_same_instant_runs_once_at_its_new_time
  Assert.Equal() Failure: Collections differ
  Expected: [2024-01-01T00:01:30.0000000Z]
  Actual:   [2024-01-01T00:01:00.0000000Z, 2024-01-01T00:01:30.0000000Z]
```

### PR

## What and why

Closes #ISSUE

The clock returns every event due at an instant before any handler runs. So when an earlier handler cancels or re-sets a timer due at the same instant, the stale event still ran its callback: a cancelled alert fired, and a moved alert fired twice. `RuntimeModule` now gives each timer registration a private lease. `CancelTimer`, re-setting the same name and disposal mark the lease cancelled, and `HandleTimer` skips events whose lease is cancelled. There is no public API change.

## Tests

`RuntimeModuleTests.Alert_cancelled_by_an_earlier_handler_at_the_same_instant_does_not_run` and `RuntimeModuleTests.Alert_moved_later_by_an_earlier_handler_at_the_same_instant_runs_once_at_its_new_time` fail without the fix. Bytex.Core.Tests (2063) and Bytex.Backtest.Tests (1003) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## tardis-newest-limit

Branch: https://github.com/Sireadell/bytex/tree/sireadell-tardis-newest-limit

### Issue

TITLE: TardisDataClient returns the oldest trades and quotes of yesterday for a request with a limit and no start

`RequestTradeTicks` / `RequestQuoteTicks` with a limit and no start, routed to the Tardis client, return the first `limit` rows of the previous UTC day instead of the most recent ones.

Where (main 1aa9c57): `src/Bytex.Adapters.Tardis/TardisDataClient.cs`. With no start, `RowsAsync` reads from the day before `end` (line 524), and `LoadTradesAsync` (line 231) and `LoadQuotesAsync` (line 263) `break` as soon as `result.Count >= limit`, keeping the earliest rows in file order.

Expected: with no start the newest rows are wanted. That is the engine's rule in `BarWindow.Capped` ("with no start ... the newest are the ones wanted"), in `BacktestEngine.History` (line 629, `Skip(result.Count - limit)`) and in `BinanceDataClient.FetchTradesAsync` (line 649, `TakeLast(cap)`). A strategy warming up from "the last 100 trades" gets trades from around 00:00 UTC yesterday, up to a day old.

Example: the day file has trades 356714548, 356714549, 356714550 (in time order). `LoadTradesAsync(key, start: null, end: 2020-04-01 01:00Z, limit: 2)` should return 356714549, 356714550 (the last two before the end). It returns 356714548, 356714549. Quotes behave the same.

Test: `TardisDataClientTests.A_limit_with_no_start_returns_the_newest_rows_before_the_end` in `tests/Bytex.Adapters.Tests/Tardis/TardisDataClientTests.cs`.

```text
Assert.Equal() Failure: Collections differ
                                                     ↓ (pos 0)
Expected: <generated>                               ["356714549", "356714550"]
Actual:   IteratorSelectIterator<TradeTick, string> ["356714548", "356714549"]
                                                     ↑ (pos 0)
```

### PR

## What and why

With no start, `TardisDataClient.LoadTradesAsync` and `LoadQuotesAsync` stopped at the first `limit` rows they read, which are the oldest rows of the previous UTC day. A request with only a limit means the newest rows, as `BarWindow.Capped`, `BacktestEngine` history and the venue data clients read it.

Now a start still counts forward and stops the read early. Without a start the read goes to the end of the window and keeps only the newest `limit` rows, trimmed in blocks so memory stays bounded by about twice the limit. `LoadBookSnapshotsAsync` is unchanged: its doc says the limit stops the read.

Closes #ISSUE

## Tests

`TardisDataClientTests.A_limit_with_no_start_returns_the_newest_rows_before_the_end` fails without the fix (it gets trades 356714548, 356714549 instead of 356714549, 356714550) and passes with it. Bytex.Adapters.Tests: 2510 passed, 5 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

