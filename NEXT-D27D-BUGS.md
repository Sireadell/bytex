# 2 more ByteX bugs ready to post (round D27d, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: sizing-max-notional, flatten-worked-order. flatten-worked-order is a third kind of order a flatten misses (others: #823 emulated stops, #4418 loss-limit flatten in-flight); name them as related. Held, branch pushed, do not post: exposure-settlement-units (MaxExposure never binds on USD-quoted USDC-settled linear contracts; repeats the quote-vs-settlement pattern of Sireadell's own #779 in another component).

---

## sizing-max-notional

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sizing-max-notional

PR title: fix(documents): cut document sizing to the instrument's MaxNotional

### Issue

TITLE: Document sizing clamps to the instrument's MaxQuantity but not its MaxNotional, so OrderPolicy denies the whole order

`Sizing.Compute` (src/Bytex.Documents/Runtime/NodeBase.cs:250) cuts a computed size to `instrument.MaxQuantity`, but never looks at `instrument.MaxNotional`. Instrument providers set MaxNotional from venue filters (Binance NOTIONAL maxNotional, OKX maxLmtAmt, Gate max_quote_amount). When a sizing mode works out a size whose value is above it, act.order / act.bracket / act.ladder / risk.sizing send that size, and OrderPolicy denies the order whole with `NOTIONAL_EXCEEDS_MAX` (src/Bytex.Core/Engines/OrderPolicy.cs:702-705). The strategy does not trade at all, when a size cut to the cap would have been accepted. This is the same thing MaxQuantity is cut for one line above.

Example: an ETHUSDT perpetual with MaxNotional 1,000 USDT, a 100,000 USDT margin account, price 100.
- Expected: the most the venue takes is 1,000 / 100 = 10 ETH, so every mode sizes 10.
- Actual: `fixed 100` gives 100 ETH, `notional 50000` gives 500 ETH, `percentOfBalance 50` gives 500 ETH (50,000 / 100). Each is worth 10,000-50,000 USDT and is denied.

Test: `SizingBoundaryTests.Sizing_stays_within_the_instrument_maximum_notional` (3 cases).

```text
  Failed Bytex.Documents.Tests.SizingBoundaryTests.Sizing_stays_within_the_instrument_maximum_notional(mode: "fixed", value: 100) [147 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 10
Actual:   100.000
  Failed Bytex.Documents.Tests.SizingBoundaryTests.Sizing_stays_within_the_instrument_maximum_notional(mode: "percentOfBalance", value: 50) [2 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 10
Actual:   500.000
  Failed Bytex.Documents.Tests.SizingBoundaryTests.Sizing_stays_within_the_instrument_maximum_notional(mode: "notional", value: 50000) [1 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 10
Actual:   500.000

Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3
```

Related but different: #3707 (OrderPolicy lets an amendment past MaxNotional, the modify path), #3555 (maxPercentOfBalance ceiling dropped when the balance is unknown), #2781 (tiered sizing ignores the held position), #1589 (inverse sizing).

### PR

## What and why

`Sizing.Compute` cut a computed size to the instrument's MaxQuantity but not to its MaxNotional, so a size past the venue's largest order value went out and OrderPolicy denied it whole (`NOTIONAL_EXCEEDS_MAX`). The size is now cut to MaxNotional in the same place as MaxQuantity, using the instrument's notional per unit at the sizing price and only when its currency matches MaxNotional's (the same comparison OrderPolicy makes).

Closes #ISSUE

## Tests

`SizingBoundaryTests.Sizing_stays_within_the_instrument_maximum_notional` (fixed, notional and percentOfBalance modes) fails on main (100 / 500 / 500 ETH instead of 10) and passes with the fix.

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

## flatten-worked-order

Branch: https://github.com/Sireadell/bytex/tree/sireadell-flatten-worked-order

PR title: fix(backtest): cancel orders worked in slices when flattening a strategy

### Issue

TITLE: Flatten with cancelOrders leaves an order being worked as TWAP running, so its next slice reopens the position the flatten just closed

`ShutdownHelper.Flatten` / `PaperShutdown.Flatten` (src/Bytex.Backtest/PaperShutdown.cs:34-35 on main) sends `CancelAllOrders` only for instruments where the strategy has an open or emulated order. An order worked by an `OrderSchedule` such as `TwapSchedule` never reaches the venue and stays `Initialized` while its slices go out (docs/concepts/orders.md: "it also never fills and never closes"). Between slices, once the last market slice has filled, the strategy has nothing open on that instrument, so no cancel-all is sent, the instruction is not cancelled, and `TwapSchedule` keeps its timer. The node keeps running after the control channel's `flatten` / `cancel-all` (NodeControl.cs:763, 773) and after `NodeController.StopAsync(id, cancelOrders, closePositions)` (NodeController.cs:203), so the next slice goes out and opens a new position. `Strategy.CancelAllOrders` already counts `IsActiveLocal` orders; the flatten does not.

Example: market buy 0.3 BTC worked as TWAP, horizon 3 s, interval 1 s, so 3 slices of 0.1. Slice 1 fills, position 0.1. Flatten (cancel + close) sends a reduce-only 0.1 close, position flat.
- Expected: 2 orders reach the venue (slice 1, the close); the TWAP stops; position stays flat.
- Actual: slices 2 and 3 go out at +1 s and +2 s (4 orders), position long 0.2 after the flatten.

Related but different: #4418 (loss-limit `OrderPolicy.Flatten` misses in-flight Submitted orders), #823 (emulated stops, fixed), #2112 (document `act.cancel` misses the TWAP instruction), #3815 (TWAP limit pieces after the horizon).

Test: `ShutdownHelperTests.Cancel_stops_an_order_being_worked_in_slices_so_its_next_slice_cannot_reopen_the_position` (tests/Bytex.Live.Tests/ShutdownHelperTests.cs)

```text
  Failed Bytex.Live.Tests.ShutdownHelperTests.Cancel_stops_an_order_being_worked_in_slices_so_its_next_slice_cannot_reopen_the_position [35 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 2
Actual:   4
  Stack Trace:
     at Bytex.Live.Tests.ShutdownHelperTests.Cancel_stops_an_order_being_worked_in_slices_so_its_next_slice_cannot_reopen_the_position() in tests/Bytex.Live.Tests/ShutdownHelperTests.cs:line 66
```

### PR

## What and why

Closes #ISSUE. `PaperShutdown.Flatten` (used by `ShutdownHelper.Flatten`: control-channel flatten and cancel-all, strategy stop with cancelOrders, node stop and halt) now also picks instruments where the strategy holds an order locally (`IsActiveLocal`), as `Strategy.CancelAllOrders` does. An order worked by a schedule stays `Initialized`, so before this a flatten between two TWAP slices did not cancel it and the next slice reopened the position. The cancel-all the coordinator then handles cancels the instruction locally, and `TwapSchedule` stops on that event.

## Tests

`ShutdownHelperTests.Cancel_stops_an_order_being_worked_in_slices_so_its_next_slice_cannot_reopen_the_position` fails without the fix (4 orders sent instead of 2) and passes with it.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally (Bytex.Live.Tests 429 passed / 10 skipped; Bytex.Backtest.Tests 1003 passed)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

