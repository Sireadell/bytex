# 2 more ByteX bugs ready to post (round 25 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: halt-unclaimed-position MEDIUM, binance-replacement-leg-report MEDIUM.

---

## halt-unclaimed-position

Branch: https://github.com/Sireadell/bytex/tree/sireadell-halt-unclaimed-position

### Issue

TITLE: TradingNode.Halt(closePositions: true) leaves open a position the node holds for no strategy

`TradingNode.Halt(cancelOrders, closePositions)` (src/Bytex.Live/TradingNode.cs:277-296 on 1aa9c57) runs `ShutdownHelper.Flatten` once per strategy in `ModuleHost.Strategies`. A position that reconciliation adopts on an instrument no strategy claims is held under `StrategyId.External`, and no strategy has that id, so the halt's flatten never reaches it. The control channel's `halt` command calls the same method (NodeControl.cs:650-655).

1.0.1 fixed this for the control channel's `flatten` (#1863): NodeControl.cs:775 now also calls `PaperShutdown.FlattenExternal`, with the test `Explicit_flatten_includes_the_unclaimed_reconciled_position`. The loss limit's flatten (`OrderPolicy.Flatten`) also closes every open position. Halt did not get the same change, although docs/concepts/risk.md and design note 0009 say `closePositions` flattens with reduce-only market orders before the halt is in force.

## Reproduction

`TradingNodeTests.Halt_with_close_positions_includes_the_unclaimed_reconciled_position`: the fake venue reports long 0.25 BTCUSDT at start, one strategy claims nothing, then `node.Halt(cancelOrders: true, closePositions: true)`.

## Expected vs actual

- Expected: one reduce-only market Sell of 0.25 under EXTERNAL, the same order `flatten` sends for this node.
- Actual: nothing is submitted. The node is halted with the position still open, and a halt now blocks any later order that would open risk.

```text
Failed Bytex.Live.Tests.TradingNodeTests.Halt_with_close_positions_includes_the_unclaimed_reconciled_position [21 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
```

## Impact

An operator who halts with `closePositions` to take the book off the venue keeps the risk of every adopted, unclaimed position. Orders adopted under EXTERNAL are not cancelled by `cancelOrders` either.

### PR

## What and why

`TradingNode.Halt(cancelOrders, closePositions)` flattened only the strategies on the node. A position or order that reconciliation adopted for no claiming strategy is held under `EXTERNAL`, so it stayed open after the halt. The control channel's `flatten` (since 1.0.1) and the loss limit's flatten already close it.

After the strategies, the halt now calls `PaperShutdown.FlattenExternal` with the halt's own `cancelOrders`/`closePositions` flags and the same Paper recovery wrapper the strategies use. `FlattenExternal` gains those as optional parameters, so the control channel's `flatten` behaves as before. Nothing public changes.

Closes #ISSUE

## Tests

`TradingNodeTests.Halt_with_close_positions_includes_the_unclaimed_reconciled_position` fails without the fix (no order is submitted) and passes with it. Bytex.Live.Tests: 429 passed, 10 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## binance-replacement-leg-report

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-replacement-leg-report

### Issue

TITLE: Binance spot: a status report after a cancel-replace shrinks a partly filled order to its remainder

**What happens**

Since 1.0.1 a spot modify sends `/api/v3/order/cancelReplace` with only the unfilled part (`BinanceExecutionClient.cs:824-825`: "Spot replaces the resting order. The engine and the futures amend endpoint use the total."). The replacement is a new venue order, so its own `origQty` is the remainder and its `executedQty` starts at 0. The stream path keeps the engine's total (`OrderUpdated` carries the total quantity, and fills use the per-trade `l`).

The REST path does not. `ParseOrderReport` (`BinanceExecutionClient.cs:1061`) reports the new leg's `origQty` and `executedQty` as the order's quantity and filled quantity. `QueryOrder` or a reconnect's mass status then reaches `OrderCoordinator.ReconcileOrderReport` (`OrderCoordinator.cs:1393`), which sees a different quantity and applies `OrderUpdated` with the remainder.

**Example**

Buy 0.5 BTC, 0.2 filled, re-priced to 24900. The venue rests 0.3 as order 29.
- Expected report: quantity 0.5, filled 0.2, so the engine still has 0.3 working (0.5 − 0.2).
- Actual: report quantity 0.3, filled 0. After reconciliation the engine order is 0.3 with 0.2 filled, so it thinks 0.1 is working while 0.3 rests at the venue. When the venue fills the 0.3, the order is overfilled and the strategy's working size and exposure are wrong in between.

**Test**

`A_status_report_of_a_spot_replacement_leg_counts_the_fills_of_the_order_it_replaced` in `tests/Bytex.Adapters.Tests/Binance/BinanceExecutionCommandTests.cs`, on 1aa9c57:

```text
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionCommandTests.A_status_report_of_a_spot_replacement_leg_counts_the_fills_of_the_order_it_replaced [163 ms]
   Assert.Equal() Failure: Values differ
Expected: 0.5
Actual:   0.30000
```

Related but different: #1064 (the request sent the full size; fixed in 1.0.1), #132 (stale venue id and superseded leg cancel on the stream), #2767 (failed replacement drops the cancel).

### PR

## What and why

Closes #ISSUE

A Binance spot modify is a cancelReplace whose new venue order rests only the unfilled remainder, while the engine keeps the order's total. `ParseOrderReport` reported the new leg's own `origQty` and `executedQty`, so a `QueryOrder` or mass-status reconciliation shrank a partly filled order to the remainder and lost its earlier fills from the count.

The client now remembers, per replacement venue order id, what the earlier legs filled (and their quote value). A spot status report for that leg adds it back to the quantity, the filled quantity and the average price, so the report describes the order the engine holds. Futures (amend in place) are unchanged. Private state only, no public API change.

## Tests

`A_status_report_of_a_spot_replacement_leg_counts_the_fills_of_the_order_it_replaced` (BinanceExecutionCommandTests) fails without the fix: the report gives quantity 0.3 instead of 0.5, and reconciling it leaves the order at 0.3 with 0.2 filled. With the fix the report is 0.5 / 0.2 at the original average, and the order keeps 0.3 working.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
