# 8 more ByteX bugs ready to post (round 16, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 20.

Posting order: binance-replace-cancel-lost, max-position-flip, drawdown-high-start, sandbox-hedge-checkpoint, mixed-reference-slippage, currency-register-builtins, sandbox-emulated-checkpoint, tiered-sizing-adds. The two sandbox checkpoint fixes edit the same test file and conflict, so whichever merges second needs a small rebase. tiered-sizing-adds is a variant of #2141 for positions that add to a holding. Held back: historical-week-grid (repeats Sireadell's own #1800 pattern).

---

## binance-replace-cancel-lost

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-replace-cancel-lost

### Issue

TITLE: Binance spot: when a cancel-replace cancels the order but fails to place the new one, the cancel is dropped and the engine keeps a dead order open

**What happens**
`BinanceExecutionClient.ModifyOrderAsync` (spot) marks the leg being replaced as superseded before calling `/api/v3/order/cancelReplace` (`src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:845`), and `HandleExecutionReport` drops any `CANCELED` report for a superseded leg (line 413). This is meant to stop the old leg's cancel from killing the replacement, and the code notes the cancel can arrive on the stream before the HTTP reply (line 841).

If the venue cancels the old order but does not place the new one (`cancelResult: SUCCESS`, `newOrderResult: FAILURE`, handled at line 852, or the same answer as an error), the catch at line 866 only removes the superseded mark. A `CANCELED` that already arrived and was dropped is never reported. The engine gets `OrderModifyRejected` and keeps the order as working, though the venue cancelled it. Nothing else will report it, so the strategy keeps managing an order that no longer exists.

**Expected vs actual**
The venue's reply says the cancel succeeded and the stream sent `CANCELED` for venue order 28, so the order's last event should be `OrderCanceled` (venue id 28). Actual: `OrderPendingUpdate`, `OrderModifyRejected`, and nothing else.

**Test**
`BinanceRecordedTests.A_replacement_whose_new_leg_fails_reports_the_early_cancel_of_the_old_leg` in `tests/Bytex.Adapters.Tests/Binance/BinanceRecordedTests.cs`. The stream `CANCELED` is delivered while the cancelReplace request is in flight, and the reply is `{"cancelResult":"SUCCESS","newOrderResult":"FAILURE"}`.

```text
Assert.Collection() Failure: Mismatched item count
Collection:     [OrderPendingUpdate { ... ClientOrderId = tracked, VenueOrderId = 28 ... }, OrderModifyRejected { ... ClientOrderId = tracked, VenueOrderId = 28, ... Reason = Binance did not place the replacement order. }]
Expected count: 3
Actual count:   2
```

### PR

## What and why

A spot cancel-replace holds back the user stream's `CANCELED` for the leg it replaces, so that the old leg's cancel does not end the replacement. When the venue cancels the old leg but fails to place the new one, that held-back cancel was thrown away with the superseded mark, and the engine kept the order open after the venue had cancelled it.

The superseded set now records the time of a cancel it held back. If the replacement fails, the client reports `OrderCanceled` for the old leg after the `OrderModifyRejected`. A successful replacement behaves as before.

Closes #ISSUE

## Tests

`BinanceRecordedTests.A_replacement_whose_new_leg_fails_reports_the_early_cancel_of_the_old_leg` fails without the fix (no `OrderCanceled` after the rejected modify) and passes with it. The existing replacement tests (`Replacement_changes_venue_id_and_suppresses_only_old_cancellations`, `A_failed_replacement_keeps_the_old_order_cancellable`) still pass. The full `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## max-position-flip

Branch: https://github.com/Sireadell/bytex/tree/sireadell-max-position-flip

### Issue

TITLE: OrderPolicy lets an order that reverses a position open past MaxPositionBase on the other side

`RiskLimits.MaxPositionBase` is documented as "The largest position a node may hold, in base-asset units ... An order that would add past the cap is denied. An order that only reduces is left alone."

`OrderPolicy.TrimToMaxPosition` (src/Bytex.Core/Engines/OrderPolicy.cs:1489-1493 on 1aa9c57) returns `null` for every order on the side opposite the holding (`reducingSide`), before it looks at the size. An order larger than the holding does not only reduce: it closes the position and opens the rest on the other side, and that new position is never compared with the cap.

Example: cap 1 BTC on BTCUSDT-PERP, long 1.000. A sell of 3.000 closes the 1 long and opens a 2.000 short, twice the cap, and is forwarded. A sell of 1.500 (opens 0.5 short) should pass.

Expected: the 3.000 sell is denied with MAX_POSITION (1 + 1 = 2 is the most a reversal may be). Actual: it is forwarded.

Test: `OrderPolicyMarginTests.A_reversal_is_held_to_max_position_on_the_side_it_opens` (tests/Bytex.Core.Tests/Engines/OrderPolicyMarginTests.cs).

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyMarginTests.A_reversal_is_held_to_max_position_on_the_side_it_opens(quantity: "3.000", approved: False)
Assert.Equal() Failure: Values differ
Expected: 0
Actual:   1
```

### PR

## What and why

`TrimToMaxPosition` skipped every order on the side opposite the holding, so an order that reversed a position could open a new position of any size on the other side, past `MaxPositionBase`. Now only an order that fits inside the holding (`WouldReduce`) is left alone; a reversal may be at most the holding plus the cap. Closes #ISSUE

## Tests

`OrderPolicyMarginTests.A_reversal_is_held_to_max_position_on_the_side_it_opens`: long 1.000, cap 1. A 1.500 sell passes; a 3.000 sell (opens 2.000 short) is denied with MAX_POSITION. The 3.000 case fails without the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## drawdown-high-start

Branch: https://github.com/Sireadell/bytex/tree/sireadell-drawdown-high-start

### Issue

TITLE: A SinceHigh drawdown limit misses a loss taken before the policy first looks, which SinceStart catches

`DrawdownBaseline.SinceHigh` is documented as "The fall from the highest mark since the node started". The level the node started at is one of those marks, so a SinceHigh drop can never be smaller than the SinceStart drop for the same account.

`OrderPolicy.NoteHigh` (src/Bytex.Core/Engines/OrderPolicy.cs:1365 on 1aa9c57) creates the first high from the PnL at the moment it is first called (the first price watch or the first adding order), not from the start mark that `OnStart` records in `_start`. A loss taken after the start and before that first look becomes the "high", so `HighDrop` reports 0.

Example: MaxDrawdown 1,000 USDT, engine started with nothing realised, a position then closed for -1,000 USDT, then a 0.010 BTC buy is submitted.
- SinceStart: down 1,000 from the start, order denied with DRAWDOWN_LIMIT (correct).
- SinceHigh: high since start is at least 0, so also down 1,000 and should be denied. Actual: forwarded, trading stays Active.

Test: `OrderPolicyLimitsTests.Drawdown_counts_a_fall_from_where_the_node_started_before_its_first_order` (tests/Bytex.Core.Tests/Engines/OrderPolicyLimitsTests.cs), both baselines.

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyLimitsTests.Drawdown_counts_a_fall_from_where_the_node_started_before_its_first_order(baseline: SinceHigh)
Assert.Empty() Failure: Collection was not empty
Collection: [SubmitOrder { ... Order = LimitOrder(BUY 0.010 bx-market:v2/BINANCE/BTCUSDT LIMIT GTC @ 50000.00, status=Initialized, client_order_id=O-ADD, ...) ... }]
```

### PR

## What and why

With `DrawdownBaseline.SinceHigh`, `NoteHigh` took its first high from wherever the account stood the first time the policy looked, so a loss between the node's start and the first order or price check was never counted, while `SinceStart` denied the same fall. The first high is now seeded from the start mark (`StartMark`), so the high since the start is never below the starting level. Closes #ISSUE

## Tests

`OrderPolicyLimitsTests.Drawdown_counts_a_fall_from_where_the_node_started_before_its_first_order` (SinceStart and SinceHigh): start, realise -1,000 USDT, submit an add with a 1,000 USDT limit; both baselines deny with DRAWDOWN_LIMIT. The SinceHigh case fails without the fix. The existing `Drawdown_denies_an_add_at_the_selected_baseline` still passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## sandbox-hedge-checkpoint

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sandbox-hedge-checkpoint

### Issue

TITLE: Paper checkpoint drops a hedging venue's position legs, so a close after restart realizes no P&L

**What happens**

A durable Paper venue with `omsType: Hedging` on a margin account is restarted from its checkpoint while it holds a position. When that position is then closed, the engine's position shows the right realized P&L, but the venue's account does not change.

`SimulatedExchange.CaptureDurableState` (src/Bytex.Backtest/SimulatedExchangeSnapshot.cs:42) saves only the net `_positions`. `RestoreDurableState` (line 87) restores only those. The hedge legs in `_hedges` are left out of the checkpoint. On a hedging venue, `ApplyFillToAccount` (src/Bytex.Backtest/SimulatedExchange.cs:1561-1570) settles a fill against its leg. After a restart no leg exists, so the reduce-only close opens a new opposite leg and `realized = leg.Apply(...)` is 0.

**Expected vs actual**

Zero-fee BTCUSDT, 10000 USDT margin account, hedging:
- buy 1 at the ask of 100, then restart from the checkpoint
- resume, quote 110/111, flatten: sell 1 at the bid of 110

Realized = (110 - 100) x 1 = +10, so the USDT balance should be 10010. The engine position does report RealizedPnl = 10. The account stays at 10000. The same steps without a restart, or on a netting venue with a restart, give 10010.

**Test**

`SandboxCheckpointTests.A_hedging_margin_position_closed_after_a_restart_realizes_its_profit` in tests/Bytex.Live.Tests/SandboxCheckpointTests.cs

```text
Failed Bytex.Live.Tests.SandboxCheckpointTests.A_hedging_margin_position_closed_after_a_restart_realizes_its_profit [883 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 10010
Actual:   10000.0000000
```

### PR

## What and why

A durable Paper checkpoint saved only the simulated venue's net positions. A hedging venue settles each fill against the leg it reduces, and those legs were not in the checkpoint. After a restart, closing a position opened a new opposite leg and realized nothing, so the venue account lost the trade's P&L. The engine's position still showed the right number.

The checkpoint now carries the hedge legs: instrument, signed quantity, average price and the position each leg belongs to. Restore validates them and puts them back. A restored leg keeps its position id, so a close aimed at that position finds it. The new snapshot field is optional, so a checkpoint without it restores as before.

Closes #ISSUE

## Tests

`SandboxCheckpointTests.A_hedging_margin_position_closed_after_a_restart_realizes_its_profit`: a hedging margin venue buys 1 at 100, restarts from its checkpoint and closes at 110. It expects the +10 USDT in the account (10010). It fails without the fix (account stays at 10000).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## mixed-reference-slippage

Branch: https://github.com/Sireadell/bytex/tree/sireadell-mixed-reference-slippage

### Issue

TITLE: Order.Slippage measures every fill of a market order against the last candle close, so adverse fills can report price improvement

**What happens**

Since 1.0.1 a simulated candle-close market fill carries its close in `OrderFilled.FillReferencePrice`. A market order working at a bar volume share fills in parts, and each part can carry a different close. `Order.ApplyFilled` (src/Bytex.Core/Model/Orders/Order.cs:426-431 on 1aa9c57) keeps only the latest reference and computes `Slippage = AvgPx - latestClose`. The average price includes earlier fills priced against earlier closes, so price movement between bars is booked as slippage.

**Expected vs actual** (buy 1, `BarVolumeShare = 0.1`, `CloseOnly`)

- Bar 1: close 100, high 110, volume 5 -> 0.5 at 105, reference 100 (5 adverse per unit, as docs/concepts/backtesting.md:279 describes)
- Bar 2: close 200, high 220, volume 5 -> 0.5 at 210, reference 200 (10 adverse)
- Expected: (0.5 x 5 + 0.5 x 10) / 1 = **7.5** adverse. Actual: 157.5 - 200 = **-42.50**. Two adverse fills are reported as price improvement.

The default `OhlcPath` mode is affected too. 0.5 at 105 (close 100), then a zero-volume bar (close 104), then 0.5 at the open 110: expected 5.5, actual 3.5. `OrderUnpacker.FromEvents` gives the same wrong value, and so do the orders report, orders.csv and the tearsheet's slippage line. In the breakout-retest and support-bounce reference runs, long market orders switch between large negative and positive slippage this way.

**Tests** (tests/Bytex.Backtest.Tests/BarExecutionTests.cs)
`Close_only_fills_that_both_slip_adversely_never_report_the_order_as_price_improvement`, `A_market_order_filled_against_two_candle_closes_reports_the_size_weighted_slippage_of_its_fills`

```text
  Failed Bytex.Backtest.Tests.BarExecutionTests.Close_only_fills_that_both_slip_adversely_never_report_the_order_as_price_improvement [55 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 7.5
Actual:   -42.50
--
  Failed Bytex.Backtest.Tests.BarExecutionTests.A_market_order_filled_against_two_candle_closes_reports_the_size_weighted_slippage_of_its_fills [35 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 5.5
Actual:   3.50
```

### PR

## What and why

A market order with no limit or trigger price takes its slippage reference from `OrderFilled.FillReferencePrice`, which is the candle close of each simulated fill. `Order.ApplyFilled` kept only the latest close and took `AvgPx - latestClose`. On an order filled across several bars, this booked the price move between bars as slippage and could report adverse fills as price improvement.

Fills measured against a candle close now add up their own slippage (`LastPx - close`, or the reverse for a sell), and the order reports the size-weighted mean. A fill without its own reference still uses the latest close, as before. Orders with a limit or trigger price are unchanged. `OrderUnpacker` replays the same code, so reconstructed orders agree.

The digests of the two reviewed reference traces (`ReferenceBacktestTests.VerifyTrace`) are updated. Only the order trace changes, and only its `Slippage` column. The fill digests, balances, P&L and commissions are the same.

Closes #ISSUE

## Tests

- `BarExecutionTests.A_market_order_filled_against_two_candle_closes_reports_the_size_weighted_slippage_of_its_fills` (expected 5.5, was 3.5)
- `BarExecutionTests.Close_only_fills_that_both_slip_adversely_never_report_the_order_as_price_improvement` (expected 7.5, was -42.50)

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

## currency-register-builtins

Branch: https://github.com/Sireadell/bytex/tree/sireadell-currency-register-builtins

### Issue

TITLE: Currency.Register before the first registry lookup is overwritten by the built-in definition

**What happens**

The built-in currency table is put into the registry lazily: `Find`, `FromCode`, `IsRegistered` and `All` run the `Currencies` static constructor first (`EnsureBuiltins`, src/Bytex.Core/Model/Primitives/Currency.cs:116), and that constructor calls `Currency.Register` for every built-in (Currency.cs:178). `Register` itself (Currency.cs:78-81) does not run it. So when a currency with a built-in code is registered before anything has read the registry, the first lookup afterwards replaces it with the built-in definition.

That is the order a fresh process restores state in: `Cache.LoadFromDatabase` registers the stored currencies (src/Bytex.Core/Caching/Cache.cs:209 on 1aa9c57), then loads instruments, and `InstrumentJson.Deserialize` resolves their codes with `Currency.FromCode` (src/Bytex.Data/InstrumentJson.cs:231). A USDC stored at 6 places comes back at the built-in 8, which is what `Cache.AddCurrency`'s own comment says persisting currencies is meant to prevent.

**Expected vs actual**

Register USDC with precision 6, then `Currency.Find("USDC")`: `Register` documents that it makes the currency resolvable by code, so the result should be that instance, precision 6. Actual: the built-in USDC, precision 8. Once anything has read the registry first, the same calls return 6, so the outcome depends only on order.

**Test**

`CurrencyTests.A_currency_registered_before_the_built_in_table_is_read_keeps_its_definition` in tests/Bytex.Core.Tests/Model/CurrencyTests.cs. It loads Bytex.Core into a fresh collectible `AssemblyLoadContext` so the registry has not been read yet, then calls only public members.

```text
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 6
Actual:   8
```

### PR

## What and why

`Currency.Register` now runs the built-in table into the registry before it stores the currency, the same way the lookups already do. Before this, a currency registered before the first lookup (a stored six-place USDC restored by a fresh process through `Cache.LoadFromDatabase`) was replaced by the built-in definition as soon as anything looked a code up. The `Currencies` static constructor calls `Register` itself; a static constructor that is already running on the thread is not run again, so this does not loop.

Closes #ISSUE

## Tests

`CurrencyTests.A_currency_registered_before_the_built_in_table_is_read_keeps_its_definition` loads Bytex.Core into a fresh collectible `AssemblyLoadContext`, registers USDC at 6 places and looks it up. Without the fix it gets the built-in USDC at 8 places.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [ ] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## sandbox-emulated-checkpoint

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sandbox-emulated-checkpoint

### Issue

TITLE: Paper checkpoint misses emulated orders held after the last venue event, so a restart loses the stop

**What happens**

On a durable Paper node, the checkpoint stores every host order of the venue (src/Bytex.Live/Sandbox/SandboxExecutionClientDurability.cs:154), but it is written only after a venue command (`SubmitOrderAsync` etc., SandboxExecutionClient.cs:688-740) or a venue event. Venue events raise `_checkpointRevision` in `RelaySink` (lines 781, 787), and `SaveChangedCheckpoint` (Durability.cs:164-168) runs after market data.

An emulated order (`emulationTrigger` set) is held by the `OrderCoordinator` and never reaches the venue. Holding it, amending it or cancelling it does not change the checkpoint. A stop placed after the last fill is missing after a restart. An amended trigger comes back at its old price.

**Expected vs actual**

Buy 1 BTC (filled), then submit a reduce-only sell stop-market at 90 with `emulationTrigger: BidAsk`. It is `Emulated`. Stop the node and start it again from the checkpoint. The position is restored, so the stop protecting it should be restored too. `cache.OrdersEmulated()` is empty, and the position has no stop.

In the same scenario, if a later limit order forces a checkpoint and the emulated stop's trigger is then amended from 90 to 80, the restored stop has trigger 90.

**Test**

`SandboxCheckpointTests.An_emulated_stop_held_after_the_last_fill_survives_a_restart` in tests/Bytex.Live.Tests/SandboxCheckpointTests.cs

```text
Failed Bytex.Live.Tests.SandboxCheckpointTests.An_emulated_stop_held_after_the_last_fill_survives_a_restart [920 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
     at ...SandboxCheckpointTests.cs:line 382   (Assert.Single(cache.OrdersEmulated()))
```

### PR

## What and why

A durable Paper venue saved its checkpoint only after its own commands and events. The engine holds, amends and cancels an emulated order without involving the venue. Those changes never reached the checkpoint. After a restart, a stop placed after the last fill was gone, and an amended trigger came back at its old price.

The sandbox now also listens to order events. On an event for one of its own instruments, it saves the checkpoint when the order has been emulated and is not at the venue yet (no venue order id). Venue-side changes keep their existing save points.

Closes #ISSUE

## Tests

`SandboxCheckpointTests.An_emulated_stop_held_after_the_last_fill_survives_a_restart` fills a buy and then holds an emulated reduce-only stop. After a restart from the checkpoint, it expects that stop in `OrdersEmulated()`. It fails without the fix (the collection is empty). I also checked by hand that an amended trigger (90 to 80) is now restored as 80.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## tiered-sizing-adds

Branch: https://github.com/Sireadell/bytex/tree/sireadell-tiered-sizing-adds

### Issue

TITLE: Document sizing on a tiered margin model ignores the position an order adds to, so the addition is refused

**What happens**

`Sizing.Affordable` (src/Bytex.Documents/Runtime/NodeBase.cs:335-355 on 1aa9c57) finds the largest affordable quantity on a non-rate margin model by charging the new lots alone: `margin.CalculateInitialMargin(instrument, lots, entry)`. When the order adds to an open position on the same side, the venue (and the engine's own `OrderPolicy.AdditionalMargin`, src/Bytex.Core/Engines/OrderPolicy.cs:797-822) charges the combined position at the tier of its combined notional. Sizing therefore returns a quantity the account cannot carry, the order policy refuses it with INSUFFICIENT_MARGIN, and the addition never trades instead of being sized down. #2141 covered a fresh position; this is an addition.

**Expected vs actual**

ETHUSDT perp (step 0.001), 20x, tiers 5% below 100,000 notional and 25% from there. Account 10,000 USDT with 2,500 locked (7,500 free). Held: 500 long at 100 (50,000 notional, needs 2,500). `act.order` buy, `onlyWhenFlat: false`, fixed 10,000.

- Any addition of 500 or more takes the position to 100,000+ and the 25% tier: at least 25,000 in total, 22,500 more than held, against 7,500 free.
- 499.999 keeps it at 99,999.9 in the 5% tier: 2,499.995 more, inside 0.995 x 7,500.

Expected 499.999. Actual 999.999 (the lots alone are 99,999.9 notional, 5% tier); the combined 1,499.999 needs 37,499.975, about 35,000 more than held.

**Test**

`SizingBoundaryTests.Tiered_sizing_counts_the_position_an_order_adds_to` in tests/Bytex.Documents.Tests/SizingBoundaryTests.cs

```text
[xUnit.net 00:00:00.76]     Bytex.Documents.Tests.SizingBoundaryTests.Tiered_sizing_counts_the_position_an_order_adds_to [FAIL]
Assert.Equal() Failure: Values differ
Expected: 499.999
Actual:   999.999
```

### PR

## What and why

Closes #ISSUE

On a tiered margin model, document sizing charged only the new lots, so an order adding to an open linear position was sized as if it started in the bottom tier. The order policy charges the increase of the combined position and refused it, so the addition never traded. `Sizing.Affordable` now does the same as `OrderPolicy.AdditionalMargin`: for a linear addition on the same side it charges the requirement of held plus added, minus what the held position already needs. Fresh positions, closing orders, inverse contracts and the rate model are unchanged.

## Tests

`SizingBoundaryTests.Tiered_sizing_counts_the_position_an_order_adds_to`: 500 held at 100, 7,500 free, 5%/25% tiers at 100,000. Without the fix the order is 999.999 (needs about 35,000 more); with it 499.999, the largest addition that stays in the 5% tier.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

