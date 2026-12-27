# 3 more ByteX bugs ready to post (round 75, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27). All MEDIUM, no exchange keys needed.

- bars-finer-tick: computed bars round trades to the tick and lot the instrument had when the aggregator started, so after a finer tick the OHLC and volume are wrong.
- hedge-close-leg-margin: on a hedging backtest venue, an order that names a leg to close (not flagged reduce-only) is charged new initial margin and can be rejected.
- order-filled-once: Documents act.order and act.bracket fire filled on a partial fill and again on completion.

---

## bars-finer-tick

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bars-finer-tick

### Issue

TITLE: Computed bars round trades to the tick and lot the instrument had when the aggregator started

**What happens**

`BarAggregator` creates its `BarBuilder` with `instrument.PricePrecision` and `instrument.SizePrecision` once, at subscribe time (`src/Bytex.Core/Engines/SamplingMethod.cs:179`). Every bar is then built with `new Price(value, precision)` and `new Quantity(_volume, _sizePrecision)` (lines 129 and 141), which round to those values. `MarketDataService.ProcessInstrument` (`MarketDataService.cs:643`) puts an updated instrument in the cache and does not touch running aggregators.

So when a venue moves to a finer tick or lot (for example, a data client refreshes instruments after a tick-size change), trades priced on the new grid are rounded back to the old grid in every tick, volume, value, time, imbalance and runs bar. Only mid bars widen their precision (the fix for #1579).

**Expected vs actual**

BTC/USDT starts at 2 price decimals and 3 size decimals, then is updated to 3 and 4. A 3-tick computed series gets these trades: 100.125 x 0.0005, 100.130 x 0.0004, 100.115 x 0.0006. The bar should be exactly those trades: O 100.125, H 100.130, L 100.115, C 100.115, V 0.0015.

What comes out instead is O 100.12, H 100.13, L 100.12, C 100.12, V 0.002. The low is above the lowest trade, the close is not the last trade, and the volume is 33% too high.

**Test**

`MarketDataServiceTests.Computed_bars_keep_the_finer_tick_of_an_updated_instrument` in `tests/Bytex.Core.Tests/Engines/MarketDataServiceTests.cs`

```text
Assert.Equal() Failure: Values differ
Expected: Tuple (100.125, 100.130, 100.115, 100.115, 0.0015)
Actual:   Tuple (100.12, 100.13, 100.12, 100.12, 0.002)
```

Related but different: #1579 (mid bars lose the half tick), #204 (split portions rounded to the tick's size precision), #407 (mid quote sizes).

### PR

## What and why

Closes #ISSUE

`BarBuilder` rounded every computed bar to the price and size precision the instrument had when the aggregator started. After an instrument update to a finer tick or lot, trades on the new grid were rounded back to the old grid, so OHLC and volume no longer matched the trades.

The builder now records the finest price and size precision its inputs arrive with (trades, quotes, source bars, and the sizes that volume and value bars split) and builds non-mid bars at the larger of that and the instrument's starting precision. Mid bars keep their existing rule, which widens only as far as each value needs. Only internal members changed; no public API changes.

## Tests

- `MarketDataServiceTests.Computed_bars_keep_the_finer_tick_of_an_updated_instrument` fails without the fix (bar came out as 100.12/100.13/100.12/100.12 with volume 0.002 instead of 100.125/100.130/100.115/100.115 with volume 0.0015).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## hedge-close-leg-margin

Branch: https://github.com/Sireadell/bytex/tree/sireadell-hedge-close-leg-margin

### Issue

TITLE: Simulated hedging venue asks a close of a leg for new margin and refuses it on a tight account

On a hedging venue (`OmsType.Hedging`), an order sent with the position id of an open leg is booked against that leg when it fills (`ApplyFillToAccount`, `src/Bytex.Backtest/SimulatedExchange.cs:1550-1561` on 1aa9c57). But the margin hold for the same order (`MarginRequirement`, line 1374) skips every position on a hedging venue (line 1379) and prices the order as a brand-new position. A close of a leg therefore needs as much free margin as opening it again, and an account whose margin is taken up by that leg cannot get out of it except with `reduceOnly`. `Strategy.ClosePosition(position, reduceOnly: false)` and any targeted close without the flag are refused.

Worked numbers (test instrument BTCUSDT-PERP, 20x, 3,000 USDT): buy 1 BTC at 50,000 posts 2,500 and pays a 25 fee, so 475 is free. A sell of 1 BTC aimed at that leg closes it, so it should hold nothing. Actual: rejected with "insufficient margin: 2500 needed, 475 free". With a 10,000 balance the same order is accepted and the leg closes (nothing left locked), which shows the venue does treat it as a close.

Related but different: #2873 (reduce-only exempt even with no leg to close), #4057 (OrderPolicy on hedging accounts), #984 (legs netted).

Test: `On_a_hedging_venue_an_order_aimed_at_a_leg_closes_it_without_new_margin` in `tests/Bytex.Backtest.Tests/MarginHoldTests.cs`.

```text
  Failed Bytex.Backtest.Tests.MarginHoldTests.On_a_hedging_venue_an_order_aimed_at_a_leg_closes_it_without_new_margin [253 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [OrderRejected { EventId = ..., EventTime = 2025-01-01T00:00:02.5000000Z, CreatedTime = 2025-01-01T00:00:02.5000000Z, ModuleHostId = TRADER-001, StrategyId = Scripted-001, MarketKey = bx-market:v2/SIM/BTCUSDT-PERP, ClientOrderId = O-20250101-000002-001-001-2, VenueOrderId = , AccountId = SIM-001, Reconciliation = False, Reason = insufficient margin: 2500.00000000 USDT needed at 20x leverage, 475.00000000 USDT free }]
```

### PR

## What and why

On a hedging venue, `SimulatedExchange.MarginRequirement` priced an order aimed at a leg (by position id) as a new position, while `ApplyFillToAccount` books its fill against that leg. A close of a leg was refused with "insufficient margin" on an account whose margin that leg was using.

The leg lookup from `ApplyFillToAccount` moves into `LegFor`, and the margin hold uses it: the part of an opposite-side order up to the targeted leg's size holds nothing, any excess pays initial margin as before. Orders that name no leg still open a leg of their own and pay for it (existing test unchanged).

Closes #ISSUE

## Tests

`MarginHoldTests.On_a_hedging_venue_an_order_aimed_at_a_leg_closes_it_without_new_margin` fails without the fix (the close is rejected) and passes with it. `Bytex.Backtest.Tests`: 1004 passed; `Bytex.Live.Tests` Sandbox/Paper: 69 passed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## order-filled-once

Branch: https://github.com/Sireadell/bytex/tree/sireadell-order-filled-once

### Issue

TITLE: act.order and act.bracket pulse filled on a partial fill, then again when the order completes

**What happens.** `TrackedOrder.OnOrderEvent` sets `PendingFilled` on every `OrderFilled` (`src/Bytex.Documents/Runtime/NodeLevels.cs:284`). `act.order` publishes it as `filled` (`src/Bytex.Documents/Catalog/Types/ActionNodes.cs:399`, `:411`), and so does `act.bracket` (`:676`). Nothing checks whether the order is done. A limit entry of 4 that fills 1 and then 3 pulses `filled` twice: first while 3 are still working, then again at completion.

A document that changes phase on `buy:filled` (both shipped examples, `support-bounce` and `breakout-retest`, do) moves on with a quarter of the position. Anything else wired to `filled` (a counter, a follow-up order, a signal) fires twice for one order. Partial fills are the default for a resting limit order against trade prints (`FillSizing.AvailableSize`) and on live venues.

**Expected.** The repo already defines `filled` for a worked order: "`filled` fires once" (docs/concepts/documents.md, TWAP section). `NodeLevels.cs:331` says "a pace that is still going is not a fill, and a node told otherwise would go on to the next thing with half a position". `WorkedOrderTests` pins one fill per order. A plain order should follow the same rule: pulse once, when it is filled in full, or when it ends with part filled (cancelled or expired), which matches what a worked order does when its pace runs out.

**Test.** `tests/Bytex.Documents.Tests/OrderBoundaryTests.cs`: `A_partly_filled_order_reports_filled_once_when_it_completes`, `A_partly_filled_order_cancelled_after_bars_reports_what_it_got`, `A_partly_filled_bracket_entry_reports_filled_once_when_it_completes`. Failure output on 1aa9c57:

```text
  Failed Bytex.Documents.Tests.OrderBoundaryTests.A_partly_filled_bracket_entry_reports_filled_once_when_it_completes [146 ms]
   Assert.Equal() Failure: Values differ
Expected: False
Actual:   True
  Failed Bytex.Documents.Tests.OrderBoundaryTests.A_partly_filled_order_reports_filled_once_when_it_completes [13 ms]
   Assert.Equal() Failure: Values differ
Expected: False
Actual:   True
  Failed Bytex.Documents.Tests.OrderBoundaryTests.A_partly_filled_order_cancelled_after_bars_reports_what_it_got [6 ms]
   Assert.Equal() Failure: Values differ
Expected: False
Actual:   True
Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3
```

Related but different: #1885 and #1854 (ladder and DCA counts on partial fills), #4279 (bracket pulses dropped on a same-bar retrigger).

### PR

## What and why

`act.order` and `act.bracket` published `filled` on every fill. A fill that left part of the order working counted, and the pulse fired again when the rest came in. A transition on `buy:filled` moved on with part of the position, and anything wired to `filled` fired twice for one order.

With this change a partial fill stays pending until the order is done. `filled` pulses once, when the order is filled in full or when it ends with part filled (cancelled or expired). That is what the node already reports for a worked (TWAP) order. `working`, `position` and `fillPrice` behave as before. `act.bracket` refreshes its entry before reading the pulse, so a synchronous fill is still reported on the same frame.

Closes #ISSUE

## Tests

`tests/Bytex.Documents.Tests/OrderBoundaryTests.cs`:
- `A_partly_filled_order_reports_filled_once_when_it_completes`
- `A_partly_filled_order_cancelled_after_bars_reports_what_it_got`
- `A_partly_filled_bracket_entry_reports_filled_once_when_it_completes`

All three fail on main and pass with the fix. The whole `Bytex.Documents.Tests` project passes (638 tests), reference backtests included.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

