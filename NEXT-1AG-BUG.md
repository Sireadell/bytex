# 1 more ByteX bug ready to post (round 54, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 25). Impact: HIGH. Caveat: Kraken's docs list stop_order_triggered as a removal reason but show no example frame; the fix assumes it arrives like the other removals (is_cancel true).

---

## kraken-futures-stop-triggered

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-futures-stop-triggered

### Issue

TITLE: Kraken futures reports a stop or take-profit as Canceled when it triggers

**What happens**

When a Kraken futures stop (`stp`) or take-profit order fires, the venue removes it from the `open_orders` feed with a delta that has `is_cancel: true` and `reason: "stop_order_triggered"`. `KrakenFuturesExecutionClient.HandleOrders` (`src/Bytex.Adapters.Kraken/KrakenFuturesExecutionClient.cs:388-395` on 1aa9c57) skips only `reason == "full_fill"`, so every other removal, this one included, becomes `GenerateOrderCanceled`. The engine closes the stop as Canceled at the moment it fires. The market (or `limit_order_from_stop`) order that it releases then fills while the strategy has already been told its protective stop is gone.

**Expected vs actual**

Kraken's `open_orders` docs list `stop_order_triggered` as "A stop order triggered. The system removed the stop order", which is separate from `cancelled_by_user`, `cancelled_by_admin` and the other cancellation reasons. `is_cancel: true` only tells the client to drop the entry from its open-order list. Expected: `OrderTriggered` for the stop, and no `OrderCanceled`. Actual: `OrderCanceled`.

**Test**

`KrakenRecordedTests.A_futures_stop_that_triggers_is_reported_triggered_not_canceled` in `tests/Bytex.Adapters.Tests/Kraken/KrakenRecordedTests.cs` accepts a StopMarket order and feeds `{"feed":"open_orders","order_id":"901","cli_ord_id":"...","is_cancel":true,"reason":"stop_order_triggered"}`.

```text
Assert.DoesNotContain() Failure: Filter matched in collection
          ↓ (pos 0)
Collection: [OrderCanceled { ..., MarketKey = bx-market:v2/KRAKEN/PF_XBTUSD, ClientOrderId = O-20231114-221320-001-001-1, VenueOrderId = 901, AccountId = KRAKEN-FUTURES, Reconciliation = False }]
```

Related but different: #4269 (flat frames with `is_cancel` false or missing are canceled), #3715 (Triggered order gets OrderAccepted on update), #3703 (triggerSignal).

### PR

## What and why

Closes #ISSUE

Kraken futures removes a stop or take-profit from `open_orders` when it fires: `is_cancel: true`, `reason: "stop_order_triggered"`. `HandleOrders` turned every removal except `full_fill` into `OrderCanceled`, so a stop that fired was closed as Canceled just before the order it released filled.

`HandleOrders` now handles `stop_order_triggered` first. If the order is ours and still in a state that allows a trigger (Submitted, Accepted, PendingUpdate, PendingCancel), it emits `OrderTriggered`. Then it returns without cancelling. Every other reason works as before.

## Tests

`KrakenRecordedTests.A_futures_stop_that_triggers_is_reported_triggered_not_canceled` fails on main with an unexpected `OrderCanceled` and passes with the fix. The full `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
