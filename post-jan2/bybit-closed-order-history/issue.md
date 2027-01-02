Since 3 December 2026, Bybit's `GET /v5/order/history` no longer returns Cancelled, Rejected or Deactivated orders unless `orderStatus` names them. When it does name them, the venue returns those orders for the past 24 hours (Bybit V5 changelog, "Get Order History", and the endpoint's reference page).

`BybitExecutionClient.GenerateOrderStatusReportsAsync` with `openOnly: false` reads `/v5/order/history` without `orderStatus` (`src/Bytex.Adapters.Bybit/BybitExecutionClient.cs:683` on main 3019939). So an order that was cancelled or rejected inside the report window is missing from the reports. Reconciliation after a restart then never learns that an order it still holds as open was cancelled on the venue.

**Expected**: an order cancelled inside the window is reported as Canceled.
**Actual**: only the filled order comes back.

## Test

`Order_history_includes_the_cancelled_orders_the_venue_returns_only_when_asked` in `BybitExecutionClientTests` serves history the way the venue now does: one filled order without `orderStatus`, and one cancelled order only when `orderStatus` asks for it. On main:

```text
Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
```

Related but different: #4243 (open orders left out when `openOnly` is false) and #1940 (single order lookup).
