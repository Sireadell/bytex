# 3 more ByteX bugs ready to post (round 19, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 21, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 21.

Posting order: close-in-flight, hyperliquid-market-book-read, bitget-spot-amend-old-leg-fill. bitget-spot-amend-old-leg-fill is close to Sireadell's own #886 (old leg's cancel) and #568 (futures twin); it is a different push (a fill) but name both as related. Held back: gate-fractional-position (branch pushed, futures position report rounds fractional contracts; #1850 already names ToQuantity dropping fractions, so it is partly reported).

---

## close-in-flight

Branch: https://github.com/Sireadell/bytex/tree/sireadell-close-in-flight

PR title: fix(documents): skip act.close triggers while its closing order is working

### Issue

TITLE: act.close sends a second closing order while the first is in flight, and the first one's fill is never reported

`act.close` (`CloseNode`, src/Bytex.Documents/Catalog/Types/ActionNodes.cs:1370-1377 on main) sends a reduce-only market order for the strategy's whole net position each time its trigger fires. It never checks whether its own closing order is still working. Until that order fills, the cache still shows the position open. So a second trigger (a pulse on the next tick, or a level that falls and rises again before the fill arrives) sends another full-size close. `Close` then calls `_order.Track(order, ...)` (line 1410), which replaces the first order. When the first order fills, `OnOrderEvent` ignores the fill because the id no longer matches. `filled` never pulses and `fillPrice` is never published, even though the position closed. The second order is left for the venue to reject as reduce-only, and the node reports that rejection.

`act.order`, `act.bracket` and, since 1.0.1, `act.scaleOut` (line 1559, `!_order.IsWorking`) all skip a trigger while their order is working. `act.close` does not.

Expected: a position of 2 gets one sell of 2. When that sell fills at 101, the next frame shows `filled = true` and `fillPrice = 101`.
Actual: two sells of 2 are sent. If the first fills, `filled` stays false.

Test: `LevelBoundaryTests.Close_avoids_a_second_in_flight_close_and_reports_the_first_fill`

```text
Assert.Single() Failure: The collection contained 2 items
Collection: [MarketOrder(SELL 2.000000 bx-market:v2/SIM/BTCUSDT MARKET GTC, status=Accepted, client_order_id=O-19700101-000000-001-001-1, venue_order_id=ack-O-19700101-000000-001-001-1, position_id=None, tags=[exit:close,node:probe]), MarketOrder(SELL 2.000000 bx-market:v2/SIM/BTCUSDT MARKET GTC, status=Accepted, client_order_id=O-19700101-000000-001-001-2, venue_order_id=ack-O-19700101-000000-001-001-2, position_id=None, tags=[exit:close,node:probe])]
```

If the single-order assertion is dropped and the first order is filled, the test fails on `filled` (`Expected: True, Actual: False`).

Related but different: #533 (act.close read venue-wide net position), #586 (scaleOut state across restarts), #1299 (fillPrice of an order filled in pieces).

### PR

## What and why

`act.close` now skips a trigger while its own closing order is still working. It says so with a `skip` event, the same way `act.order`, `act.bracket` and `act.scaleOut` already do. Before this change, a second trigger sent another full-size reduce-only close and the node stopped tracking the first one. The first order's fill then never set `filled` or `fillPrice`.

Closes #ISSUE

## Tests

- `LevelBoundaryTests.Close_avoids_a_second_in_flight_close_and_reports_the_first_fill`: fails on main with two closing orders sent; passes with the fix.
- `dotnet test tests/Bytex.Documents.Tests -c Debug`: 636 passed, 0 failed.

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

## hyperliquid-market-book-read

Branch: https://github.com/Sireadell/bytex/tree/sireadell-hyperliquid-market-book-read

PR title: fix(hyperliquid): reject a market order whose book read fails

### Issue

TITLE: Hyperliquid: a market order whose book read fails is never rejected and stays Initialized

**What happens**

Hyperliquid has no market order type, so `HyperliquidExecutionClient` reads `l2Book` to price a market order as an IOC limit (`MarketPriceAsync`, `src/Bytex.Adapters.Hyperliquid/HyperliquidExecutionClient.cs:612` on main). In `SubmitOrderAsync` the wire-building step (lines 543-557) catches only `NotSupportedException` and `HyperliquidApiException`. A transport failure on that read (an `HttpRequestException` once the HTTP wrapper runs out of retries, or an `IOException`), or a body that is not JSON (`JsonException`), escapes `SubmitOrderAsync`.

`OrderCoordinator.Route` (`src/Bytex.Core/Engines/OrderCoordinator.cs:829-840`) only logs a faulted submit. So the order is never Submitted, never Rejected and never sent. It stays `Initialized` with no venue id, so reconciliation can't find it either.

**Expected vs actual**

Nothing reached the venue, so the order should end as `OrderRejected` with the failure as its reason. In 1.0.1 the same client handles every non-cancellation failure this way in `ModifyOrderAsync` and `CancelOrderAsync`, and in `SubmitOrderAsync` itself once the order is sent (line 578). Actual: the exception propagates and no order event is produced.

**Test**

`HyperliquidRecordedTests.A_market_order_whose_book_read_fails_is_rejected_rather_than_left_unsent` makes the `l2Book` read fail with the same synthetic transport loss that the existing amendment test uses.

```text
Failed Bytex.Adapters.Tests.Hyperliquid.HyperliquidRecordedTests.A_market_order_whose_book_read_fails_is_rejected_rather_than_left_unsent [118 ms]
  Error Message:
   System.IO.IOException : synthetic transport loss
  Stack Trace:
   ...
   at Bytex.Adapters.Hyperliquid.HyperliquidHttp.InfoAsync(...) in .../HyperliquidCommon.cs:line 848
   at Bytex.Adapters.Hyperliquid.HyperliquidExecutionClient.MarketPriceAsync(...) in .../HyperliquidExecutionClient.cs:line 684
   at Bytex.Adapters.Hyperliquid.HyperliquidExecutionClient.WireAsync(...) in .../HyperliquidExecutionClient.cs:line 612
   at Bytex.Adapters.Hyperliquid.HyperliquidExecutionClient.SubmitOrderAsync(...) in .../HyperliquidExecutionClient.cs:line 545
```

Related but different: #200 (refusals in `response.data.statuses`, already handled by `CheckStatus` in 1.0.1) and #2266 (engine drops an `OrderRejected` for a Released emulated order; here no event is produced at all).

### PR

## What and why

Closes #ISSUE

`SubmitOrderAsync` caught only `NotSupportedException` and `HyperliquidApiException` while building the order wire. A transport or parse failure of the `l2Book` read a market order needs escaped the method, and the coordinator only logs a faulted submit, so the order stayed `Initialized`, unsent and never rejected. The wire step now catches every failure except a requested cancellation, the same way `ModifyOrderAsync` and `CancelOrderAsync` already do, and rejects the order with the venue's detail or the exception message. Nothing has been sent at that point, so a rejection is safe.

## Tests

- `HyperliquidRecordedTests.A_market_order_whose_book_read_fails_is_rejected_rather_than_left_unsent` fails on main (`System.IO.IOException : synthetic transport loss` escapes `SubmitOrderAsync`) and passes with the fix.
- `dotnet test tests/Bytex.Adapters.Tests -c Debug`: 2510 passed, 5 skipped, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (none: private change)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (none)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## bitget-spot-amend-old-leg-fill

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-spot-amend-old-leg-fill

PR title: fix(bitget): confirm a spot amend only from the replacement order

### Issue

TITLE: Bitget spot: a fill on the original order during a cancel-replace confirms the amend with the original's price, size and venue id

A Bitget spot amend is a cancel-replace: the venue cancels order `X` and places `X-R`. If `X` trades once more before the cancel (common, since amends happen at the touch), its `partially_filled` push arrives while the engine order is `PendingUpdate`.

`BitgetExecutionClient.HandleOrderUpdate` (src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:431 on main) confirms the amend from any `live`/`new`/fill push while the order is `PendingUpdate`, without checking which leg sent it. So the old leg's fill emits `OrderUpdated` with the OLD leg's size, price and venue order id (0.08 @ 100, venue `1`) before the fill. The order leaves `PendingUpdate`; when `X-R` then pushes `live` (0.09 @ 95, venue `2`), the order is `PartiallyFilled`, so it falls through to `OrderAccepted` (line 454), a transition `Order` has no entry for from `PartiallyFilled`. The engine keeps price 100 and venue id `1` while the venue works 0.09 @ 95.

Expected: the old leg's fill is booked as a fill only; the amend is confirmed by `X-R` (venue `2`, price 95). Futures amend in place and are unaffected.

Test: `BitgetExecutionClientTests.Spot_fill_on_the_replaced_order_does_not_confirm_the_amend`

```text
Failed Bytex.Adapters.Tests.Bitget.BitgetExecutionClientTests.Spot_fill_on_the_replaced_order_does_not_confirm_the_amend [434 ms]
  Error Message:
   Assert.IsType() Failure: Value is not the exact type
Expected: typeof(Bytex.Core.Model.Events.OrderFilled)
Actual:   typeof(Bytex.Core.Model.Events.OrderUpdated)
```

Related but different: #567 (no OrderUpdated at all on amends), #112 (replacement pushes dropped), #886 (old leg's cancel cancels the amended order), #2466 (replacement size for a partly filled order).

### PR

## What and why

Closes #ISSUE

On spot, `HandleOrderUpdate` now confirms an amend only from the replacement order: the push must carry the replacement's client id and a venue order id the engine order does not already have. A fill on the original while the cancel-replace is in flight is booked as a fill and nothing more. Futures keep their existing in-place confirmation.

## Tests

`BitgetExecutionClientTests.Spot_fill_on_the_replaced_order_does_not_confirm_the_amend` fails without the fix (the old leg's fill produces an `OrderUpdated` carrying its own price and venue id) and passes with it.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

