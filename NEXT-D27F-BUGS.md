# 3 more ByteX bugs ready to post (round D27f, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: twap-cancel-resting-slice, count-bars-restart, sampled-warmup-span. twap-cancel-resting-slice: closest is #2112/#2113 (act.cancel, Documents only). count-bars-restart is the twin of astrorehan's #284/#285 (time bars only); name it. sampled-warmup-span: name #1523 and Sireadell's #5376 as related. Held, branch pushed, do not post: volume-bar-replay (backtest walks non-time bars beside matched minute bars; #840 left it on purpose and Sireadell's #3694 is the same pattern for mark bars).

---

## twap-cancel-resting-slice

Branch: https://github.com/Sireadell/bytex/tree/sireadell-twap-cancel-resting-slice

PR title: fix(core): cancel a TWAP order's resting slices when it is cancelled

### Issue

TITLE: Cancelling an order worked by TwapSchedule leaves its resting limit slice working, so it fills after the cancel

**What happens:** a strategy submits a limit order with `orderScheduleId: TWAP` and later calls `CancelOrder(parent)`. The parent is cancelled locally and `TwapSchedule` stops sending new slices, but a limit slice already resting at the venue is never cancelled. When the price comes down to it, it fills, after the strategy was told the order is cancelled.

**Where (main 0cc833d):** `src/Bytex.Core/Trading/TwapSchedule.cs:125` (`OnOrderEvent`) only calls `Stop`, and `Stop` (line 169) only removes the timer. Nothing cancels `Cache.OrdersForExecSpawn(parent)`. The same gap exists after the last slice has gone out, since the order is then no longer in `_working`.

**Expected vs actual:** `docs/concepts/orders.md:128` says "Cancelling the instruction stops the slices". Documents `act.cancel` already cancels both the instruction and its open slices (#2112/#2113), so a C# strategy calling `CancelOrder` should get the same outcome. Test: buy 0.2 limit at 49,000 in 2 slices; slice 1 (0.1) rests at ask 50,000; the parent is cancelled at 1.7 s; ask falls to 48,900 at 2.0 s. Expected: slice Canceled, net position 0. Actual: slice Filled, net position 0.1.

**Test:** `TwapScheduleTests.Cancelling_a_limit_order_cancels_the_slice_still_resting_for_it` (tests/Bytex.Backtest.Tests)

```text
[xUnit.net 00:00:00.67]     Bytex.Backtest.Tests.TwapScheduleTests.Cancelling_a_limit_order_cancels_the_slice_still_resting_for_it [FAIL]
  Failed Bytex.Backtest.Tests.TwapScheduleTests.Cancelling_a_limit_order_cancels_the_slice_still_resting_for_it [275 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Canceled
Actual:   Filled
```

Related but different: #2112 (act.cancel did not find the local instruction; slices not yet sent), #2947 (slices sent after a GTD deadline), #5814 (hedging slices open their own positions).

### PR

## What and why

Closes #ISSUE. When an order worked by `TwapSchedule` is cancelled, the schedule now also cancels any slice of it that is still working (not closed, not already pending cancel). Before, only future slices stopped, so a resting limit slice could fill after the strategy was told the order was cancelled. This also covers a cancel that comes after the last slice has gone out. Documents `act.cancel` already gets this result by cancelling open slices itself; a direct `CancelOrder` on the parent now matches it.

## Tests

- `TwapScheduleTests.Cancelling_a_limit_order_cancels_the_slice_still_resting_for_it` fails without the fix (slice Filled, net position 0.1) and passes with it.
- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally (Bytex.Backtest.Tests 1004/1004)
- [ ] Not applicable

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (none: no public API change)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (none)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## count-bars-restart

Branch: https://github.com/Sireadell/bytex/tree/sireadell-count-bars-restart

PR title: fix(core): start tick, volume, value and flow bars afresh after a restart

### Issue

TITLE: After MarketDataService stops and starts again, tick, volume, value, imbalance and runs bars finish the partial bar from before the stop

`MarketDataService.OnStop` calls `Stop()` on every active aggregator (`StopTimers`, src/Bytex.Core/Engines/MarketDataService.cs:185), and `OnStart` (line 161) carries on with the same aggregators. `TimeBarAggregator.Stop` (src/Bytex.Core/Engines/SamplingMethod.cs:398-406) throws away its open window. That was the fix for #284. `BarAggregator.Stop` (SamplingMethod.cs:277) does nothing, though, and the tick, volume and value aggregators and the imbalance/runs bases inherit it. Each one keeps its half-built bar and its progress (`_cumulative`, the flow, the tick-rule sign) through the stop. `InformationBarAggregator.ResetState` (InformationBars.cs:119) was written for "a series restarted after a gap", but nothing calls it.

Repro: a computed `tick/2/last` bar, Start, a trade at 100, Stop, Start, then trades at 200 and 210.
- Expected: one bar from the two trades after the restart, O=L=200, volume 2. This is what a time bar does across the same stop.
- Actual: the trade at 200 closes a bar with O=L=100. That bar mixes a pre-stop trade with a post-stop one, and every bar after it is shifted by one. Volume, tickimbalance and tickruns bars do the same.

Test: `MarketDataServiceTests.A_restarted_service_starts_count_bars_afresh_like_time_bars` (tick, volume, tickimbalance, tickruns)

```text
Failed Bytex.Core.Tests.Engines.MarketDataServiceTests.A_restarted_service_starts_count_bars_afresh_like_time_bars(aggregation: "tick") [8 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Tuple (200.00, 200.00, 2.000)
Actual:   Tuple (100.00, 100.00, 2.000)
Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4
```
(The volume, tickimbalance and tickruns cases fail with the same values.)

Related but different: #284/#285 (the same fix, made for TimeBarAggregator only), #5488 (what ResetState clears; it notes the method has no callers), #1265 (timers leaked on stop).

### PR

## What and why

`BarAggregator.Stop` now resets the builder and calls a new internal `ResetProgress`. Volume and value bars zero their cumulative progress there, and information bars call `ResetState`. A restart then starts a fresh bar for every non-time kind, the way #284 made `TimeBarAggregator.Stop` do. No public surface changes (the new member is internal).

Closes #ISSUE

## Tests

`MarketDataServiceTests.A_restarted_service_starts_count_bars_afresh_like_time_bars` (4 cases) fails without the fix: the first bar after the restart opens at the pre-stop price 100 instead of 200.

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

## sampled-warmup-span

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sampled-warmup-span

PR title: fix(documents): warm up enough primary bars for windows sampled from a slower series

### Issue

TITLE: Warm-up leaves ind.slope / ind.zscore / cond.holdFor on a slower series not ready: it asks for their lookback in source bars, but they sample only on primary frames

**What happens.** Say `ind.slope` (lookback 2), `ind.zscore` (period 3) and `cond.holdFor` (3 bars) read a 5-minute series, and the document's primary series is 1-minute. Since #1523 these nodes take one sample per primary frame on which their source has closed (`DocumentStrategy.cs:941`, `EvaluationPlan.cs:42`). But frames only run on primary bars, in warm-up too (`DocumentStrategy.cs:593`). `WarmupPlan.Needed` (`Warmup.cs:103-110`) still counts their lookback against the source series, and nothing against the primary series. So the warm-up replays only the last few primary bars. Most of the 5-minute history goes by with no frame, so the windows are still not ready when the strategy goes live. On a live restart, a 1h slope on a 1m document stays not ready for hours.

**Expected vs actual.** History: 1-minute bars for minutes 1-20, plus 5-minute closes 100/110/120/130 at minutes 5/10/15/20. Live: one bar at minute 21. Four source closes fill all three windows. Slope = (130 − 110) / 2 = 10. Actual: primary need 0 → `RequestSize(1)` = 3 primary bars replayed (18-20) → 2 samples → `slope:ready` false.

**Test.** `DocumentFrameTests.Warm_up_fills_windows_sampled_from_a_slower_series`

```text
[xUnit.net 00:00:01.14]     Bytex.Documents.Tests.DocumentFrameTests.Warm_up_fills_windows_sampled_from_a_slower_series [FAIL]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: True
Actual:   False
  Stack Trace:
     at Bytex.Documents.Tests.DocumentFrameTests.Warm_up_fills_windows_sampled_from_a_slower_series() in tests/Bytex.Documents.Tests/DocumentFrameTests.cs:line 253
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1
```

Related but different: #1522/#1523 (sampling on the source series, which this follows on from), #5376 (holdFor on a slower series after a restart), #3586 (supplied history cut to 1000 bars), #236 (lookback keys).

### PR

## What and why

Closes #ISSUE

Windows sampled from a slower series (`ind.slope`, `ind.zscore`, `cond.pattern.divergence`, `cond.holdFor`) move only on a primary frame on which their source closed. `WarmupPlan.Needed` now also asks for enough primary bars to span the source closes they need: lookback × ceil(source interval / primary interval), capped at `MaxRequest`. This applies only when both series are time bars and the source is slower. Nothing else changes.

## Tests

- `DocumentFrameTests.Warm_up_fills_windows_sampled_from_a_slower_series` fails without the fix (slope not ready after the warm-up) and passes with it.
- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally (Bytex.Documents.Tests 636/636)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

