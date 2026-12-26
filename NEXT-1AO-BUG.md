# 1 more ByteX bug ready to post (round 67, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 26). Impact: LOW. Engine core, no exchange keys needed. Bytex.Core.Tests and Bytex.Backtest.Tests pass with the fix.

---

## provider-first-window

Branch: https://github.com/Sireadell/bytex/tree/sireadell-provider-first-window

### Issue

TITLE: TimeBarAggregator withholds the first window built from finer provider bars, so a stored-bar backtest loses its first computed bar

**What happens.** A computed time series (for example 5-minute) can be built from finer provider bars (1-minute). `TimeBarAggregator.Finish` withholds any window whose open is before `_watchingFrom`, the clock time at `Start()` (`src/Bytex.Core/Engines/SamplingMethod.cs:391` and `:497` on 1aa9c57). That rule is right for ticks, but a provider bar covers its whole interval: an aggregator that starts during the first minute still receives every minute bar of the window. A stored-bar backtest starts its clock at the first element's time, which is the first minute bar's close (00:01), so the strategy subscribes at 00:01 and the 00:00-00:05 window is always dropped, though all five minute bars arrive.

The 1.0.1 CHANGELOG entry that added the rule says: "Bars aggregated from ticks only: stored-bar backtests and venue-streamed bars are unaffected."

**Expected vs actual.** Clock at 00:01, aggregator started, minute bars stamped 00:01 to 00:05 at closes 100, 101, 102, 103, 104 (volume 1 each). Hand-computed 5-minute bar: open 100.00, high 104.00, low 100.00, close 104.00, volume 5.000, stamped 00:05. Actual: no bar, `Incomplete` = 1.

**Impact (LOW).** A backtest of computed bars on a stored-bar catalog loses its first bar, so warm-up needs one bar more and the first signal comes one bar late. It also differs from the same run started on the boundary.

**Test.** `SamplingMethodTests.Provider_bars_received_from_the_first_finer_close_publish_the_first_window` in `tests/Bytex.Core.Tests/Engines/SamplingMethodTests.cs`. On 1aa9c57:

```text
Failed Bytex.Core.Tests.Engines.SamplingMethodTests.Provider_bars_received_from_the_first_finer_close_publish_the_first_window [2 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
Failed!  - Failed:     1, Passed:    40, Skipped:     0, Total:    41
```

Related but different: #2788 and #5523 (last finer interval had no trades), #2945 (queued close after restart), #1459 (empty bars after a withheld window).

### PR

## What and why

Closes #ISSUE

`TimeBarAggregator` withheld every window that opened before the aggregator started, even when the window was built from finer provider bars. A provider bar covers its whole interval, so a window is fully watched when its first finer bar closed at or after the start. `Finish` now counts the window's source interval as covered (zero for ticks, so tick windows keep the old rule). A stored-bar backtest, which starts its clock at the first bar's close, now gets its first computed bar.

## Tests

- `Provider_bars_received_from_the_first_finer_close_publish_the_first_window`: fails on main (no bar), passes with the fix.
- `Provider_bars_still_withhold_a_window_whose_earlier_finer_bars_were_missed`: a start after finer bars were missed still withholds the window.
- `Bytex.Core.Tests`: 2063 passed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

