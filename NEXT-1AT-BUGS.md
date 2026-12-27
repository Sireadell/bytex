# 3 more ByteX bugs ready to post (round 71, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27). All MEDIUM, engine core, no exchange keys needed.

- hedged-twap-one-position: on a hedging account a TWAP entry becomes one position per slice.
- late-fill-venue-id: a late fill from a replaced order leg makes the old venue order id current again, so later cancels aim at a dead order. Nearest: own #3016 (Bitget adapter path, before the amend is confirmed).
- history-behind-live-bar: a warm-up history reply that lands after a live bar feeds indicators older bars after newer ones, and the overlapping bar twice.

---

## hedged-twap-one-position

Branch: https://github.com/Sireadell/bytex/tree/sireadell-hedged-twap-one-position

### Issue

TITLE: On a hedging account, each TWAP slice opens its own position when the order names none

**What happens.** With `OmsType.Hedging`, a market order worked by `TwapSchedule` and submitted without a position id becomes one position per slice. `TwapSchedule.Send` submits each slice under `Cache.PositionIdFor(parent)` (`src/Bytex.Core/Trading/TwapSchedule.cs:166`), which is null for a new entry. At the fill, `OrderCoordinator.ResolvePositionId` (`src/Bytex.Core/Engines/OrderCoordinator.cs:1175`) finds no assigned position. The venue names none, so it makes a new `P-...` id each time (line 1198). An OTO exit already inherits its entry's position (line 1180), but a slice is not mapped to its parent's.

**Expected vs actual.** A buy of 0.3 worked in 3 slices of 0.1:
- Expected: one long position of 0.3. The existing test `On_a_hedging_venue_every_slice_lands_on_the_position_the_order_was_submitted_under` says slices that forget their position "would leave one instruction as three positions". It only covers an order submitted with an explicit position id.
- Actual: three positions of 0.1. `ClosePosition` on the one the strategy reads closes 0.1 and leaves 0.2 open.

**Impact (MEDIUM).** A trader who TWAPs into a hedged position ends up with N small positions. A close, stop or risk rule tied to "the position" covers only one slice's share, and the rest stays open.

**Tests.** `tests/Bytex.Backtest.Tests/TwapScheduleTests.cs`: `On_a_hedging_venue_slices_of_a_new_order_build_one_position` and `On_a_hedging_venue_closing_the_position_of_a_new_order_closes_all_of_it`. Output on 1aa9c57:

```text
  Failed Bytex.Backtest.Tests.TwapScheduleTests.On_a_hedging_venue_closing_the_position_of_a_new_order_closes_all_of_it [66 ms]
  Error Message:
   Assert.All() Failure: 2 out of 3 items in the collection did not pass.
[1]: Item:  Position(LONG 0.100 bx-market:v2/SIM/BTCUSDT-PERP, id=P-20250101-000002-002, avg_px_open=50000.0, realized_pnl=0.00000000 USDT)
[2]: Item:  Position(LONG 0.100 bx-market:v2/SIM/BTCUSDT-PERP, id=P-20250101-000003-003, avg_px_open=50000.0, realized_pnl=0.00000000 USDT)
  Failed Bytex.Backtest.Tests.TwapScheduleTests.On_a_hedging_venue_slices_of_a_new_order_build_one_position [67 ms]
  Error Message:
   Assert.Single() Failure: The collection contained 3 items
Collection: [Position(LONG 0.100 ..., id=P-20250101-000001-001, ...), Position(LONG 0.100 ..., id=P-20250101-000002-002, ...), Position(LONG 0.100 ..., id=P-20250101-000003-003, ...)]
```

Related but different: #2125 (OTO exits on hedging, the parent/child twin of this), #5347 (Documents `TrackedOrder` reading a worked order's position).

### PR

## What and why

On a hedging account, a slice of a worked (TWAP) order that was submitted without a position got a fresh `P-...` id at its fill, so one order worked in N slices became N positions. `OrderCoordinator.ResolvePositionId` now treats a spawned order like an OTO exit: when the venue names no position, the slice goes to the position its parent is bound to, and the first slice's new position is bound to the parent so later slices are submitted under it too (which also keeps the simulated venue's legs in step). Venue-supplied position ids and netting are unchanged.

Closes #ISSUE

## Tests

`tests/Bytex.Backtest.Tests/TwapScheduleTests.cs`: `On_a_hedging_venue_slices_of_a_new_order_build_one_position` (one position of 0.3, not three of 0.1) and `On_a_hedging_venue_closing_the_position_of_a_new_order_closes_all_of_it` (one close flattens). Both fail without the fix. Backtest, Core, Live and Documents test projects pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## late-fill-venue-id

Branch: https://github.com/Sireadell/bytex/tree/sireadell-late-fill-venue-id

### Issue

TITLE: A late fill on the leg a cancel-replace retired makes the old venue order id current again

On an amend-by-replace venue a modify cancels venue order `A` and places `B`; the engine learns `B` from the `OrderUpdated`. If `A` traded just before its cancel, that trade can be reported after the amend (the stream is behind the HTTP reply). The fill is the order's, but `A` no longer exists.

`Order.Apply` (src/Bytex.Core/Model/Orders/Order.cs:296-300 on main 1aa9c57) makes the venue id of *any* event current whenever it differs from the current one. So the late fill carrying `A` switches `Order.VenueOrderId` back to `A` and appends `A` to `VenueOrderIds` a second time. `Cache.VenueOrderIdFor` (Cache.cs:1011) then returns `A`, and every `CancelOrder`/`ModifyOrder` built from the order (Strategy.cs:349, 361, 380; OrderSchedule.cs:171, 177) names the dead leg. On Binance spot the next amend marks `A` instead of `B` as superseded (BinanceExecutionClient.cs:842), so the stream's CANCELED for `B` is reported and the engine order is cancelled while the new leg works.

Expected (the order's own history, as in `A_cancel_replace_that_changes_the_venue_order_id_keeps_the_history_of_ids`): current id stays `B`, history `[A, B]`, `A` still finds the order. Actual: current id `A`, history `[A, B, A]`.

Test: `CacheOrderAndPositionIndexTests.A_late_fill_on_a_replaced_leg_keeps_the_replacement_as_the_venue_order_id` (tests/Bytex.Core.Tests/Caching/CacheOrderAndPositionIndexTests.cs)

```text
Failed Bytex.Core.Tests.Caching.CacheOrderAndPositionIndexTests.A_late_fill_on_a_replaced_leg_keeps_the_replacement_as_the_venue_order_id [88 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: V-O-1-R
Actual:   V-O-1
```

Related but different: #3016 (Bitget adapter confirms an amend from the old leg's fill while PendingUpdate), #886 and #132 (old leg's cancel push), #885 (Bitget cancels by the original client id).

### PR

## What and why

Closes #ISSUE

`Order.Apply` made the venue order id of any event current when it differed from the current one. After an amend-by-replace (venue order `A` replaced by `B`), a late fill on the retired leg `A` switched the order back to `A`, so `Cache.VenueOrderIdFor` and every cancel/modify built from the order named a venue order that no longer exists. An id the order already holds in `VenueOrderIds` is now not made current again; a new id still is, and the old id still finds the order through the cache.

## Tests

`CacheOrderAndPositionIndexTests.A_late_fill_on_a_replaced_leg_keeps_the_replacement_as_the_venue_order_id` fails without the fix (`Expected: V-O-1-R`, `Actual: V-O-1`). Bytex.Core.Tests (2062), Bytex.Adapters.Tests, Bytex.Live.Tests and Bytex.Backtest.Tests pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## history-behind-live-bar

Branch: https://github.com/Sireadell/bytex/tree/sireadell-history-behind-live-bar

### Issue

TITLE: A bar history reply that arrives after a live bar feeds the module's bar indicators older bars and the same bar twice

**What happens**

A runtime module warms its indicators the documented way: `RegisterIndicatorForBars`, `SubscribeBars` and `RequestBars` from `OnStart` ("registered indicators are updated with them", docs/concepts/strategies.md). In a live node the request is answered asynchronously, so a live bar can close and reach `HandleBar` (src/Bytex.Core/Trading/RuntimeModule.cs:333 on 1aa9c57) before the reply. `DeliverHistory` (RuntimeModule.cs:413-425) then applies every bar of the reply to the indicators without looking at what they already took: bars older than the live one go in after it, and the live bar, which the reply also contains, goes in a second time.

**Example**

Indicator registered for 1-minute bars. Request for the last 3 bars is in flight; the 00:03 bar closes live; the reply holds 00:01, 00:02, 00:03.

Expected: the indicator sees each bar once, in time order. It already holds 00:03 and cannot be rewound, so the older bars must not be applied after it: `[00:03]` (the reply still reaches `OnHistoricalData`).
Actual: `[00:03, 00:01, 00:02, 00:03]`. An SMA(3) then reads (00:01+00:02+00:03)/3 instead of including the newest bar once; EMA/RSI state is built from a series that runs backwards. Signals right after start are computed from wrong values.

Related but different: #2940 (stale or repeated reply after reset), #2245 (backtest answer includes a bar not yet dispatched), #903/#2786 (cache, not indicators).

**Test**

`RuntimeModuleTests.History_answered_after_a_live_bar_does_not_feed_bar_indicators_older_bars` in tests/Bytex.Core.Tests/Trading/RuntimeModuleTests.cs:

```text
  Failed Bytex.Core.Tests.Trading.RuntimeModuleTests.History_answered_after_a_live_bar_does_not_feed_bar_indicators_older_bars [50 ms]
  Error Message:
   Assert.Equal() Failure: Collections differ
Expected: [2024-01-01T00:03:00.0000000Z]
Actual:   [2024-01-01T00:03:00.0000000Z, 2024-01-01T00:01:00.0000000Z, 2024-01-01T00:02:00.0000000Z, 2024-01-01T00:03:00.0000000Z]
                                         ↑ (pos 1)
```

### PR

## What and why

Closes #ISSUE

`RuntimeModule.DeliverHistory` applied every bar of a history reply to the bar indicators, even when a live bar of the same series had already been applied while the request was in flight. The indicators then took older bars after a newer one and the overlapping bar twice.

The module now remembers, per candle series, the newest live bar its indicators took (cleared on reset), and `DeliverHistory` skips indicator updates for reply bars at or before it. Replies that arrive before any live bar are applied as before, in the order they come; `OnHistoricalData` and `OnDataResponse` still receive the whole reply. Private change, no API surface update.

## Tests

`RuntimeModuleTests.History_answered_after_a_live_bar_does_not_feed_bar_indicators_older_bars` fails without the fix (indicator sees `[00:03, 00:01, 00:02, 00:03]`) and passes with it. Bytex.Core.Tests (2062) and Bytex.Backtest.Tests (1003) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
