# 3 more ByteX bugs ready to post (round D27h, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: fill-before-account-state, order-atr-offset-warmup, twap-parent-venue-max. fill-before-account-state adds an optional OrderEventHandler to the test helper ScriptedStrategy; say so in the PR. order-atr-offset-warmup: name #339/#340 as related. twap-parent-venue-max: name #2953 and #228 as related, and if twap-cancel-resting-slice (NEXT-D27F) is posted first, check both branches still apply cleanly.

---

## fill-before-account-state

Branch: https://github.com/Sireadell/bytex/tree/sireadell-fill-before-account-state

PR title: fix(backtest): publish the account before the fill it moved

### Issue

TITLE: Simulated venue publishes a fill before its account state, so an exit placed from the fill callback is denied INSUFFICIENT_BALANCE

`SimulatedExchange.OnFilled` (src/Bytex.Backtest/SimulatedExchange.cs:1167-1168 on main) calls `Client.RaiseFilled(...)` and only then `Client.RaiseAccountState(...)`. The comment above it already says RaiseFilled "can re-enter the venue through strategy callbacks", and the venue's own books (ApplyFillToAccount, Reserve/Release) are updated first for that reason, but the account the engine reads is still the one from before the fill while the strategy handles it.

So when a strategy answers an entry fill with its exit, the most common way to place a take-profit, OrderPolicy checks that exit against stale balances. Spot account with 1,000 USDT and no BTC: a market buy of 5 BTC fills. The venue now holds 5 BTC. A sell limit for 5 BTC submitted from OnOrderEvent(OrderFilled) needs 5 BTC free. Expected: accepted. Actual: denied, because the cached account still shows 0 BTC. The same path runs in paper trading (SandboxExecutionClient uses SimulatedExchange). On a live venue the balance update can trail the fill; on the simulator the engine picks the order itself, and it picks the wrong one.

Test: `CashAccountTests.An_exit_sent_from_the_fill_callback_sees_the_coins_the_fill_bought` (tests/Bytex.Backtest.Tests).

```text
Failed Bytex.Backtest.Tests.CashAccountTests.An_exit_sent_from_the_fill_callback_sees_the_coins_the_fill_bought [274 ms]
  Error Message:
   Denied: INSUFFICIENT_BALANCE: 5.00000000 BTC required, 0.00000000 BTC free
```

Related but different: #79 and #2204 (OnFilled releasing holds on partial fills), #2289 (market order from a fill callback takes a level twice), #173 (tearsheet picks a pre-fill balance at a shared timestamp), #230 (stale margins in MarginAccount.Apply).

### PR

## What and why

`SimulatedExchange.OnFilled` now publishes the account state the fill produced before it dispatches the fill. Before, a strategy reacting to the fill (for example a spot take-profit selling what was just bought) was checked by OrderPolicy against the balances from before the fill and denied `INSUFFICIENT_BALANCE`. The venue's own balances and holds are already updated at that point, so the account state is complete; only the order of the two events changes.

Closes #ISSUE

## Tests

- `CashAccountTests.An_exit_sent_from_the_fill_callback_sees_the_coins_the_fill_bought` fails without the fix (`Denied: INSUFFICIENT_BALANCE: 5.00000000 BTC required, 0.00000000 BTC free`) and passes with it. `ScriptedStrategy` gets an optional `OrderEventHandler` so a test can act on an order event.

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

## order-atr-offset-warmup

Branch: https://github.com/Sireadell/bytex/tree/sireadell-order-atr-offset-warmup

PR title: fix(documents): skip act.order when its wired atr has no value for an ATR offset

### Issue

TITLE: act.order places a limit or stop at the raw price when its ATR offset's wired atr has no value yet

`act.order` can move its price input by an offset in ATR multiples (`offset.unit = "atr"`), read from the wired `atr` input. In 1.0.1 the node skips a trigger when a wired `price` or `quantity` has no value (`src/Bytex.Documents/Catalog/Types/ActionNodes.cs:463`), and #339 made `act.trail` and `risk.exit` hold the stop when ATR is missing. `act.order` never got the same check for `atr`. `ApplyOffset` (`ActionNodes.cs:352`) reads a missing atr as `(atr ?? 0m) * value`, so an ATR still warming up (short warm-up history, or a slower series) gives an offset of 0 (`ActionNodes.cs:483`).

Example: buy, `orderType = "stopMarket"`, offset 2 ATR, price input 100.
- Expected: the trigger is skipped while atr has no value (as for a missing wired price/quantity). With atr = 3 the stop goes at 100 + 2 × 3 = 106.
- Actual: a buy stop at 100, at the market, so it triggers at once and enters without the breakout filter. A limit buy meant for 94 rests at 100.

Test: `OrderBoundaryTests.Atr_offset_with_wired_atr_not_ready_does_not_place_the_order_at_the_raw_price`

```text
Failed Bytex.Documents.Tests.OrderBoundaryTests.Atr_offset_with_wired_atr_not_ready_does_not_place_the_order_at_the_raw_price(orderType: "limit", expected: 94) [155 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [LimitOrder(BUY 1.000000 bx-market:v2/SIM/BTCUSDT LIMIT GTC @ 100.00, status=Initialized, client_order_id=O-19700101-000000-001-001-1, venue_order_id=None, position_id=None, tags=[node:probe])]
Failed Bytex.Documents.Tests.OrderBoundaryTests.Atr_offset_with_wired_atr_not_ready_does_not_place_the_order_at_the_raw_price(orderType: "stopMarket", expected: 106) [5 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [StopMarketOrder(BUY 1.000000 bx-market:v2/SIM/BTCUSDT STOPMARKET GTC trigger 100.00 [Default], status=Initialized, client_order_id=O-19700101-000000-001-001-1, venue_order_id=None, position_id=None, tags=[node:probe])]
```

The offset parameter's text says "without [the atr input] there is no offset". That covers an unwired atr, and the fix leaves that case alone. Market orders are not affected (the offset doesn't apply to them). Related but different: #339/#340 (missing ATR in act.trail/risk.exit), #848 (omitted offset unit/value defaults), #732 (wired quantity with no value).

### PR

## What and why

`act.order` skips a trigger when a wired price or quantity has no value, but a wired `atr` with no value yet was read as 0 for an ATR offset, so a limit or stop order went out at the raw price input (a buy stop at the market triggers at once). The node now skips the trigger in that case for non-market orders, the way #339 made `act.trail` and `risk.exit` hold. An unwired atr still means no offset, as the parameter text says.

Closes #ISSUE

## Tests

`OrderBoundaryTests.Atr_offset_with_wired_atr_not_ready_does_not_place_the_order_at_the_raw_price` (limit and stopMarket) fails without the fix (an order at 100) and passes with it (no order while atr is missing; 94 / 106 once atr = 3). Bytex.Documents.Tests: 637 passed, 0 failed.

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

## twap-parent-venue-max

Branch: https://github.com/Sireadell/bytex/tree/sireadell-twap-parent-venue-max

PR title: fix(core): check a TWAP parent against the venue maximum per slice

### Issue

TITLE: OrderPolicy denies a TWAP order above the venue's MaxQuantity, though only its smaller slices ever reach the venue

A parent order handed to an execution schedule (e.g. `TwapSchedule`) never goes to the venue; the schedule sends it in slices, and every slice passes through `OrderPolicy` again on its way out. But `OrderPolicy.HandleSubmitOrder` (src/Bytex.Core/Engines/OrderPolicy.cs:460) runs the parent through `CheckOrder` like any venue order, so the instrument's per-order maxima are applied to the whole instruction: `CheckQuantity` (OrderPolicy.cs:868-870, `QUANTITY_EXCEEDS_MAX`) and the `MaxNotional` checks (OrderPolicy.cs:694-704 and 838-840). Splitting a size the venue will not take in one order is the main reason to use TWAP, and that is exactly the order that is refused.

Example: instrument with `MaxQuantity = 0.5`, TWAP horizon 4 s, interval 1 s, market buy of 1.0.
- Expected: four slices of 0.25 (each under 0.5, each still checked by the policy), position 1.0.
- Actual: the parent is denied `QUANTITY_EXCEEDS_MAX: 1.000 > 0.500`, nothing is sent.

Test: `TwapScheduleTests.An_order_above_the_venue_maximum_is_worked_in_slices_the_venue_accepts` (tests/Bytex.Backtest.Tests).

```text
Failed Bytex.Backtest.Tests.TwapScheduleTests.An_order_above_the_venue_maximum_is_worked_in_slices_the_venue_accepts [190 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [OrderDenied { ... MarketKey = bx-market:v2/SIM/BTCUSDT-MAX, ClientOrderId = O-20250101-000001-001-001-1, ... Reason = QUANTITY_EXCEEDS_MAX: 1.000 > 0.500 }]
```

Related but different: #2953 / PR #3445 (TWAP slices below MinNotional: the slices, not the parent), #228 (quote quantity on slices), #2947 (slices after GTD), #5465 (released OTO children skip OrderPolicy). The user-configured `MaxNotionalPerOrder` risk cap is left applying to the parent on purpose.

### PR

## What and why

`OrderPolicy.CheckOrder` treated an order handed to an execution schedule as if it went to the venue whole, so a TWAP parent above the instrument's `MaxQuantity` or `MaxNotional` was denied although only its slices ever reach the venue. An order with an `OrderScheduleId` and no `ExecSpawnId` (the parent) now skips the instrument's per-order maxima; its slices are still checked against them when the schedule submits them, and the configured `MaxNotionalPerOrder` cap, margin, limits and caps still apply to the parent.

Closes #ISSUE

## Tests

`TwapScheduleTests.An_order_above_the_venue_maximum_is_worked_in_slices_the_venue_accepts` fails on main (parent denied `QUANTITY_EXCEEDS_MAX`) and passes with the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

