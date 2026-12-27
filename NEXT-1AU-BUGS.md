# 3 more ByteX bugs ready to post (round 72, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27).

- stop-reducing: MEDIUM-HIGH. With cancelOrdersOnStop, a strategy can place a new order during the 2 s stop pause; it is accepted and left working when the node disconnects.
- bybit-option-mark-tick: MEDIUM. Bybit option mark and index prices are rounded to the 5 USDT premium tick, so a mark under 2.5 is published as 0. PR #4685 edits the same two lines.
- cancel-all-overtakes-submit: LOW-MEDIUM. In a backtest with order latency above cancel latency, a cancel-all that overtakes a submission is lost and the order later fills. Near #711 (fixed, different layer).

---

## stop-reducing

Branch: https://github.com/Sireadell/bytex/tree/sireadell-stop-reducing

### Issue

TITLE: TradingNode.StopAsync lets strategies place new orders during its shutdown pause, so cancelOrdersOnStop leaves orders at the venue

**What happens**

With `cancelOrdersOnStop` (or `closePositionsOnStop`), `TradingNode.StopAsync` sends the cancels and closes (src/Bytex.Live/TradingNode.cs:1039 on 1aa9c57), waits two seconds (line 1044), and only then stops the runtime and the strategies (line 1058). Through that pause the strategies are still running and the trading state is still `Active`. A strategy that answers a cancel by quoting again, or a close by entering again, gets its new order accepted. Nothing cancels it, the clients disconnect, and the order stays working at the venue after the node has gone.

`Halt(cancelOrders, closePositions)` (line 292) already handles this: it flattens and then sets `Halted`, so the strategies cannot put the orders back. `StopAsync` does not.

**Expected** (docs/concepts/live.md, Shutdown: `StopAsync` "cancels all open orders"): once `cancelOrdersOnStop` is set, the stopped node leaves none of its strategies' orders open.
**Actual:** the replacement bid is `Accepted` after `StopAsync` returns.

**Test**

`TradingNodeTests.Cancel_orders_on_stop_leaves_no_order_a_strategy_places_while_the_node_is_stopping` (tests/Bytex.Live.Tests/TradingNodeTests.cs). A strategy rests one limit bid and quotes it again on `OrderCanceled`, which is how a market maker behaves. The node stops with `CancelOrdersOnStop = true`.

```text
[xUnit.net 00:00:02.61]     Bytex.Live.Tests.TradingNodeTests.Cancel_orders_on_stop_leaves_no_order_a_strategy_places_while_the_node_is_stopping [FAIL]
  Failed Bytex.Live.Tests.TradingNodeTests.Cancel_orders_on_stop_leaves_no_order_a_strategy_places_while_the_node_is_stopping [2 s]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: ["O-20261227-104251-001-001-2 Accepted"]
```

**Related but different:** #2463 (a cancelled token aborts the stop), #5378 (a control-channel stop does not wait), #825 (journal stops before OnStop), #3597 (recovery routing on stop).

### PR

## What and why

`TradingNode.StopAsync` flattens with `cancelOrdersOnStop` / `closePositionsOnStop` and then waits two seconds. During that wait the strategies are still running in `Active`, so an order a strategy places then (a requote after its cancel, a re-entry after its close) is accepted and left at the venue after the node stops. This change puts an active node in `Reducing` before the flatten, which is what `Halt` does. A strategy's own closes, including closes from `OnStop`, still go through. A node that is already `Halted` or `Reducing` is not changed. docs/concepts/live.md now says this.

Closes #ISSUE

## Tests

`TradingNodeTests.Cancel_orders_on_stop_leaves_no_order_a_strategy_places_while_the_node_is_stopping` fails on main: the requoted bid is `Accepted` after the stop. It passes with the fix, and the rest of `Bytex.Live.Tests` passes too (429 passed, 10 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bybit-option-mark-tick

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bybit-option-mark-tick

### Issue

TITLE: Bybit options: mark and index prices are rounded to the 5 USDT premium tick, so a mark below 2.5 is published as 0

**What happens**

`BybitDataClient.HandleTicker` builds the option `MarkPriceUpdate` and `IndexPriceUpdate` with `instrument.MakePrice(...)` (`src/Bytex.Adapters.Bybit/BybitDataClient.cs:489` and `:494` on 1aa9c57). `MakePrice` snaps to the instrument's order tick (`Instrument.cs:186`), and a BTC option's tick is 5 USDT (`tickSize "5"` in `BybitPayloads.OptionInstruments`). But the venue publishes an option's mark and the underlying's index to many decimals: the recorded `publicTrade.BTC` row in `BybitPayloads.OptionPublicTrades` has `mP "238.7827077"` and `iP "83885.18491835"` for `BTC-25JUN27-106000-C-USDT`.

So a mark moves by up to half a tick, and any mark under 2.5 USDT is published as **0**. Far out-of-the-money options often have no two-sided book, and then `HandleOptionTopOfBook` publishes no quote (`:525`). The mark is the only price left to value the position, and it reads zero.

**Expected vs actual** (a ticker carrying the venue's own values)

| field | venue sends | expected | published |
|---|---|---|---|
| call markPrice | 238.7827077 | 238.7827077 | 240 |
| indexPrice | 83885.18491835 | 83885.18491835 | 83885 |
| put markPrice | 2.4 | 2.4 | 0 |

A mark or index is a reference price. Nothing rests an order at it, so the order tick does not apply.

**Test**

`BybitInverseAndOptionTests.An_option_ticker_publishes_the_mark_and_index_the_venue_sent_not_rounded_to_the_premium_tick` in `tests/Bytex.Adapters.Tests/Bybit/BybitInverseAndOptionTests.cs`

```text
  Failed Bytex.Adapters.Tests.Bybit.BybitInverseAndOptionTests.An_option_ticker_publishes_the_mark_and_index_the_venue_sent_not_rounded_to_the_premium_tick [182 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Tuple (238.7827077, 83885.18491835, 2.4)
Actual:   Tuple (240, 83885, 0)
```

Related but different: #4683 is about the venue sending an empty or `"0"` mark. Here the venue sends a real positive mark and the adapter rounds it to zero. The `> 0` guard in #4685 checks the raw value, so it does not catch this.

### PR

## What and why

On the option family, `BybitDataClient.HandleTicker` snapped `markPrice` and `indexPrice` to the premium tick (5 USDT on BTC options). The venue publishes both to many decimals, so a mark of 238.7827077 came out as 240, and any mark below 2.5 came out as 0. With no two-sided book, that zero mark was the only price an illiquid option position was valued at.

This change keeps an option's mark and index at the precision the venue sent them (at least the instrument's price precision, at most `Price.MaxPrecision`). The spot, linear and inverse families keep their current rounding, which an existing test pins, so the change stays limited to options.

Closes #ISSUE

## Tests

`BybitInverseAndOptionTests.An_option_ticker_publishes_the_mark_and_index_the_venue_sent_not_rounded_to_the_premium_tick` sends option tickers with the venue's own mark and index values (taken from the recorded `publicTrade.BTC` row) plus a 2.4 mark. On main it fails with `Actual: Tuple (240, 83885, 0)`. With the fix it passes, and the rest of `Bytex.Adapters.Tests` passes too (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## cancel-all-overtakes-submit

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cancel-all-overtakes-submit

### Issue

TITLE: A cancel-all that reaches the simulated venue before an in-flight order leaves that order working, and it fills

With a latency model whose insert latency is longer than its cancel latency, `CancelAllOrders` sent while an order is still on its way reaches the venue first. `SimulatedExchange.CancelAll` (src/Bytex.Backtest/SimulatedExchange.cs:1037) cancels only the pending OTO children and what the matching engine already holds (`OrderMatchingEngine.ProcessCancelAll`, src/Bytex.Backtest/OrderMatchingEngine.cs:844). The order that has not arrived yet is not touched and nothing is reported for it. When it arrives it is accepted, rests and fills.

A single `CancelOrder` in the same race is handled: the venue refuses it ("order not found at venue") and `OrderCoordinator` sends it again on acceptance (`_cancelOnArrival`, src/Bytex.Core/Engines/OrderCoordinator.cs:902-907; test `A_cancel_that_overtakes_its_own_submission_is_sent_again_when_the_order_arrives`). `HandleCancelAll` (OrderCoordinator.cs:535) has no such path, so the cancel-all is simply lost.

Example (same setup as the existing single-cancel test): insert 500 ms, cancel 0 ms. Buy limit 1 @ 99.00 sent at t=1.000 s (arrives 1.500 s), `CancelAllOrders` at t=1.050 s (arrives 1.050 s), ask 99.00 at t=3.000 s.
- Expected: the order ends Canceled with no fill, as with `CancelOrder`.
- Actual: the order fills 1 @ 99.00 at t=3.000 s.

Related but different: #711 (default `ExecutionClientBase.CancelAllOrdersAsync` skipped Submitted orders), #4418 (loss-limit flatten picks markets without in-flight orders).

Test: `LatencyModelTests.A_cancel_all_that_overtakes_a_submission_still_cancels_the_order_when_it_arrives` in tests/Bytex.Backtest.Tests/LatencyModelTests.cs.

```text
Failed Bytex.Backtest.Tests.LatencyModelTests.A_cancel_all_that_overtakes_a_submission_still_cancels_the_order_when_it_arrives [31 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [OrderFilled { EventId = 9e7850fd-7d42-49e7-987f-dce9333a82b2, EventTime = 2025-01-01T00:00:03.0000000Z, CreatedTime = 2025-01-01T00:00:03.0000000Z, ModuleHostId = TRADER-001, StrategyId = Scripted-001, MarketKey = bx-market:v2/SIM/BTCUSDT, ClientOrderId = O-20250101-000001-001-001-1, VenueOrderId = V-1, AccountId = SIM-001, Reconciliation = False, TradeId = T-1, PositionId = bx-market:v2/SIM/BTCUSDT-Scripted-001, OrderSide = Buy, OrderType = Limit, LastQty = 1.000, LastPx = 99.00, Currency = USDT, Commission = 0.09900000 USDT, LiquiditySide = Maker, Info = , FillReferencePrice = , IsBuy = True, IsSell = False }]
  Stack Trace:
     at Bytex.Backtest.Tests.LatencyModelTests.A_cancel_all_that_overtakes_a_submission_still_cancels_the_order_when_it_arrives() in tests/Bytex.Backtest.Tests/LatencyModelTests.cs:line 276
```

### PR

## What and why

Closes #ISSUE

A cancel-all that reaches the simulated venue before an order still in flight found nothing to cancel, and the order then rested and filled. A single cancel in the same race is refused and re-sent on acceptance; the cancel-all now gets the same treatment:

- `SimulatedExchange.CancelAll` refuses ("order not found at venue") each matching order that is still on its way (status Initialized or Released at the venue), as a per-order cancel that overtook it would be refused.
- `OrderCoordinator.HandleCancelAll` remembers the matching orders the venue had not answered for yet (routed or Submitted). A cancel refusal for one of them is treated like a refused single cancel: owed on arrival, sent again when the order is accepted. The mark is dropped on the order's first answer other than OrderSubmitted and on `Reset`.

When the cancel-all arrives after the order, nothing changes: the venue cancels it and no extra cancel or refusal is produced. The coordinator change also covers a refusal of the per-order cancels the default `ExecutionClientBase.CancelAllOrdersAsync` sends for Submitted orders. No public API change.

## Tests

`LatencyModelTests.A_cancel_all_that_overtakes_a_submission_still_cancels_the_order_when_it_arrives` (tests/Bytex.Backtest.Tests) fails without the fix (the order fills 1 @ 99.00) and passes with it. Bytex.Backtest.Tests, Core.Tests, Live.Tests, Documents.Tests and Adapters.Tests pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
