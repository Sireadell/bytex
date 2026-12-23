# 2 more ByteX bugs ready to post (round 36 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: modify-other-strategy-order MEDIUM (rests on the engine's own cancel/submit ownership checks more than on docs), day-order-arrival-session LOW (may need a rebase after #3496).

---

## modify-other-strategy-order

Branch: https://github.com/Sireadell/bytex/tree/sireadell-modify-other-strategy-order

### Issue

TITLE: OrderCoordinator sends a modify for another strategy's working order to the venue, while it refuses the same cancel

**What happens**

On a node running two strategies on the same instrument and account, strategy A can amend strategy B's resting order. `OrderCoordinator.HandleModifyOrder` (src/Bytex.Core/Engines/OrderCoordinator.cs:461-467 on 1aa9c57) checks the command's strategy only for an emulated order (line 469). A working order goes straight to `Route`. `OrderPolicy.HandleModifyOrder` does not compare strategies either. The venue then reprices or resizes B's order, and B gets an `OrderUpdated` it never asked for. The simulated venue does this too (`SimulatedExchange.Modify`, src/Bytex.Backtest/SimulatedExchange.cs:958).

The engine's other paths keep a strategy to its own orders:
- `PrepareCancel` (line 494) refuses a cancel whose `StrategyId` or `MarketKey` does not match the order ("matching order not found").
- The emulated modify branch rejects a mismatch.
- `Strategy.SubmitOrder` throws for an order that "belongs to X, not Y".

A strategy that reads `Cache.OrdersOpen(marketKey: id)` without `strategyId:` and moves what it finds will move other strategies' orders. Its cancel of those same orders is refused.

**Expected vs actual**

Expected: a modify naming another strategy's order is not sent, the same as the cancel. Actual: the cancel is refused and the modify is routed.

**Test**

`OrderCoordinatorRoutingTests.Modify_naming_another_strategys_order_is_not_sent_to_the_venue` in tests/Bytex.Core.Tests/Engines/OrderCoordinatorRoutingTests.cs. Strategy OTHER-002 holds an accepted limit order. S-001 sends a cancel and a modify for it. The cancel assertion passes, and the modify assertion fails:

```text
Failed Bytex.Core.Tests.Engines.OrderCoordinatorRoutingTests.Modify_naming_another_strategys_order_is_not_sent_to_the_venue [94 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [ModifyOrder { CommandId = 8afb181c-0439-4fba-bf66-46c385b099bf, CreatedTime = 2024-01-01T00:00:00.0000000Z, ModuleHostId = TESTER-001, StrategyId = S-001, MarketKey = bx-market:v2/BINANCE/BTCUSDT, ClientId = , ClientOrderId = O-1, VenueOrderId = V-O-1, Quantity = , Price = 49000.00, TriggerPrice =  }]
```

Related but different: #148 (an emulated modify routed to the venue), #2861 (modify skips risk limits), #3006 (cancel-all reaching other strategies).

### PR

## What and why

`OrderCoordinator.HandleModifyOrder` sent a modify for another strategy's working order to the venue. It refuses the same thing for a cancel (`PrepareCancel`) and for an emulated order. One strategy could reprice or resize another strategy's resting order on a shared instrument. A modify whose `StrategyId` or `MarketKey` does not match the cached working order is now logged and not routed, the same as a cancel. Modifies of unknown orders and of emulated orders behave as before.

Closes #ISSUE

## Tests

`OrderCoordinatorRoutingTests.Modify_naming_another_strategys_order_is_not_sent_to_the_venue` fails without the fix: the venue client receives the `ModifyOrder`. Bytex.Core.Tests (2062), Bytex.Documents.Tests (635) and Bytex.Backtest.Tests (1003) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## day-order-arrival-session

Branch: https://github.com/Sireadell/bytex/tree/sireadell-day-order-arrival-session

### Issue

TITLE: Simulated venue expires a DAY order on arrival when it was sent before the close and reaches the venue after it

**What happens**

On arrival, `OrderMatchingEngine.SubmitOrder` calls `ExpireIfDue(order, ts)` (src/Bytex.Backtest/OrderMatchingEngine.cs:647 on 1aa9c57). The order is not accepted yet, so the DAY check at line 994 falls back to `order.TsAccepted ?? order.CreatedTime`, i.e. the time the strategy made it. With insert latency, an order created just before the session end and arriving just after it is judged to have "ended" its session and is expired at once. It is never accepted and never rests anywhere.

**Expected vs actual**

`TradingSession` (src/Bytex.Backtest/TradingSession.cs) says an instant at or after the end of day belongs to the next session ("an order placed a minute after the close is an order for tomorrow"), and `HasEnded` is documented as "a session boundary between when an order was accepted and now". The venue first sees the order when it arrives, so that is when it is placed.

Session ending 21:00 UTC, latency 500 ms, buy limit 99.50 DAY sent at 20:59:59.800, arrives 21:00:00.300 (session of 2 Jan). Ask 99.40 at 22:00, same session.
- Expected: accepted at 21:00:00.300, filled at 99.50 at 22:00.
- Actual: `Expired` at 21:00:00.300, no fill.

Same with the default continuous session for an order sent just before UTC midnight.

**Test**

`TradingSessionTests.A_day_order_that_reaches_the_venue_after_the_close_works_in_the_next_session` in tests/Bytex.Backtest.Tests/TradingSessionTests.cs:

```text
  Failed Bytex.Backtest.Tests.TradingSessionTests.A_day_order_that_reaches_the_venue_after_the_close_works_in_the_next_session [24 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Expired
```

Related but different: #573 (a GTD order arriving after its expiry still fills), #3495 (expiry only checked when data arrives), #2108 (DAY order on daily bars).

### PR

## What and why

Closes #ISSUE

When a new order reaches the simulated venue, the expiry check ran before the order was accepted, so a DAY order's session was taken from its creation time. With insert latency, an order sent just before the session end and arriving just after it was expired on arrival without ever resting. The arrival check now treats the arrival instant as when a not-yet-accepted order was placed, so such an order works in the next session, as `TradingSession` describes. Orders that were already accepted (held bracket legs released later) keep their acceptance time, and GTD handling is unchanged.

## Tests

`TradingSessionTests.A_day_order_that_reaches_the_venue_after_the_close_works_in_the_next_session` fails without the fix (`Expected: Filled, Actual: Expired`) and passes with it. `Bytex.Backtest.Tests` passes in full (1004 tests); the sandbox tests in `Bytex.Live.Tests` pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
