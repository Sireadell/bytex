# 1 more ByteX bug ready to post (round 31 of this session, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: MEDIUM.

---

## emulated-stop-bar-range

Branch: https://github.com/Sireadell/bytex/tree/sireadell-emulated-stop-bar-range

### Issue

TITLE: An emulated LastPrice stop misses a bar that trades through its trigger and closes back

**What happens**

An order held in the engine (`emulationTrigger: LastPrice`) is judged in `OrderCoordinator.Touched` (src/Bytex.Core/Engines/OrderCoordinator.cs:700-710) on `Cache.Price(id, PriceType.Last)`. On a bar feed with no trade ticks that falls back to the bar's close (src/Bytex.Core/Caching/Cache.cs:668). The bar's high and low are never looked at. So a bar that trades through the trigger and closes back does not release the order.

docs/concepts/orders.md says: "A stop is reached when the market trades at its trigger or through it". The simulated venue reads the same bar as open, low, high, close (backtesting.md, `OhlcPath`), so the same stop held at the venue fills on that bar.

**Example (hand check)**

A sell stop at 49,000 is placed on a minute bar's close. The next minute bar is O 50,000 / H 50,000 / L 48,800 / C 49,500. The low of 48,800 is at or below 49,000, so the market traded through the trigger.

- Expected: the stop is released and fills, just like the same stop with `TriggerType.Default`.
- Actual: the stop stays `Emulated` because it only sees 49,500. If the market then recovers, the position is never protected.

**Test**

`A_bar_that_trades_through_a_stop_reaches_it_whether_the_venue_or_the_engine_holds_it` in tests/Bytex.Backtest.Tests/OrderEmulationTests.cs. It runs the same script twice, with the trigger held at the venue and held here. On 1aa9c57:

```text
  Failed Bytex.Backtest.Tests.OrderEmulationTests.A_bar_that_trades_through_a_stop_reaches_it_whether_the_venue_or_the_engine_holds_it(trigger: LastPrice) [31 ms]
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Emulated
Failed!  - Failed:     1, Passed:     5, Skipped:     0, Total:     6, Duration: 506 ms - Bytex.Backtest.Tests.dll (net10.0)
```

The `TriggerType.Default` case passes.

Related but different: #874 (mark/bid-ask triggers falling back to the last trade) and #358 (which bar series `Cache.Price` reads).

### PR

## What and why

Closes #ISSUE

An order held in the `OrderCoordinator` with `emulationTrigger: LastPrice` was judged on a bar's close only, because `Cache.Price(Last)` falls back to the bar close. A bar that traded through the trigger and closed back left the order `Emulated`. The simulated venue fills the same stop on the same bar, and docs/concepts/orders.md says a stop is reached "when the market trades at its trigger or through it".

`OnPriceForEmulation` now passes a bar to `Review`. A new `TouchedWithin` judges the order on the bar's high (buy stop, sell if-touched) or low (sell stop, buy if-touched). The release price is the trigger, or the bar's open when the bar gapped through it. It only applies when all of these hold:
- the trigger is `LastPrice`
- the bar is a time bar of last prices and not a revision
- the order was held since the bar began, so a low printed before the order existed cannot set it off

In every other case the existing close/last-trade check is unchanged.

## Tests

- `Bytex.Backtest.Tests.OrderEmulationTests.A_bar_that_trades_through_a_stop_reaches_it_whether_the_venue_or_the_engine_holds_it`: the same bar script with the trigger at the venue and held here. The `LastPrice` case fails without the fix (`Expected: Filled, Actual: Emulated`).
- `Bytex.Core.Tests.Engines.OrderEmulationTests.A_bar_reaches_a_stop_on_its_range_once_the_stop_was_held_for_all_of_it`: a stop held for the whole bar is released at its trigger, and one placed half way through the bar is not. The first case fails without the fix.
- Core (2063), Backtest (1005), Documents (635) and Live (428) test projects pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
