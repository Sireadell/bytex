# 1 more ByteX bug ready to post (round 61, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 25).

---

## gate-close-order-report

Impact: MEDIUM. Assumes the open-orders list shows size 0 for a resting close order (Gate documents placing them at size 0).

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gate-close-order-report

### Issue

TITLE: Gate futures: a resting close-position order (size 0) is reported as a zero-quantity buy and breaks reconciliation

**What happens**

Gate places a close-position order with `size` 0: `close: true` in single position mode, `auto_size: close_long|close_short` with `reduce_only` in dual mode. The venue sizes it from the position only when it fills, so while it rests the open-orders list carries it with `size` 0 and `is_close` true.

`GateFuturesExecutionClient.ParseOrder` (`src/Bytex.Adapters.Gate/GateFuturesExecutionClient.cs:935` on 1aa9c57) turns that row into an `OrderStatusReport` with `Quantity = 0` and `OrderSide = Buy` (from `size >= 0`). Reconciliation then adopts it as an external order. `OrderCoordinator.CreateExternalOrder` builds a `LimitOrder`, and the `Order` constructor throws `ArgumentException: Order quantity must be positive` (`src/Bytex.Core/Model/Orders/Order.cs:38`). `ReconcileMassStatus` stops at that report. The fills and positions after it are never reconciled, and `TradingNode` records a failed reconciliation on every cycle for as long as the close order rests (for example one placed from the Gate app).

**Expected vs actual**

Expected: the order reports hold no zero-quantity entry, and reconciliation finishes. A close-position order has no fixed size or side until it fills, and its fills still arrive as fills.
Actual: a report with `Quantity = 0.0000, OrderSide = Buy`, then a throw during reconciliation.

**Test**

`A_resting_close_position_order_does_not_become_a_zero_sized_report_that_breaks_reconciliation` in `tests/Bytex.Adapters.Tests/Gate/GateRecordedExecutionTests.cs`. Failure on 1aa9c57:

```text
Assert.All() Failure: 1 out of 2 items in the collection did not pass.
[1]: Item:  OrderStatusReport { AccountId = GATE-FUTURES, MarketKey = bx-market:v2/GATE/BTC_USDT, ClientOrderId = , VenueOrderId = 900000002, OrderSide = Buy, OrderType = Limit, TimeInForce = Gtc, OrderStatus = Accepted, Quantity = 0.0000, FilledQuantity = 0.0000, ... }
     Error: order 900000002 reported with quantity 0.0000
```

With the report assertions removed, the reconciliation step fails on 1aa9c57 with:

```text
Actual:   System.ArgumentException: Order quantity must be positive. (Parameter 'init')
   at Bytex.Core.Model.Orders.Order..ctor(OrderInitialized init) in src/Bytex.Core/Model/Orders/Order.cs:line 38
   at Bytex.Core.Engines.OrderCoordinator.CreateExternalOrder(OrderStatusReport report, Nullable`1 owner) in src/Bytex.Core/Engines/OrderCoordinator.cs:line 1530
   at Bytex.Core.Engines.OrderCoordinator.ReconcileOrderReport(...) in src/Bytex.Core/Engines/OrderCoordinator.cs:line 1347
```

Related but different: #5245 (Bitget malformed zero-size rows), #3859 (Gate status-report identity checks).

### PR

## What and why

`GateFuturesExecutionClient.ParseOrder` now skips an order row whose `size` is 0. That is Gate's close-position order (`close` in single mode, `auto_size` in dual mode), which the venue sizes from the position only when it fills. Before this change the row became a zero-quantity buy report. Adopting it threw in the `Order` constructor and aborted the whole mass-status reconciliation, positions included, for as long as the close order rested. Fills of such an order are unaffected and still reach reconciliation as fill reports.

Closes #ISSUE

## Tests

`GateRecordedExecutionTests.A_resting_close_position_order_does_not_become_a_zero_sized_report_that_breaks_reconciliation` fails on main: the report has quantity 0, and reconciling the mass status throws `Order quantity must be positive`. It passes with the fix. The full `Bytex.Adapters.Tests` run is green (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

