# 4 more ByteX bugs ready to post (round D27g, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: spot-base-fee-position, reconcile-replaced-leg-trade, exit-phase-exits, cap-working-entries. spot-base-fee-position edits one existing test's made-up venue report (1.000 to 0.990 BTC); say so in the PR. reconcile-replaced-leg-trade: name Sireadell's #5816 as related. exit-phase-exits: name #1540 as related (time stop only, fixed). cap-working-entries touches the same OrderPolicy lines as cap-instrument-per-strategy (NEXT-D27C); post that one first and rebase this branch on it if it conflicts; name #640 as related.

---

## spot-base-fee-position

Branch: https://github.com/Sireadell/bytex/tree/sireadell-spot-base-fee-position

PR title: fix(core): book a spot buy's base-currency fee out of the position

### Issue

TITLE: Spot buy with its fee in the base currency books the gross fill, so the close leaves the fee as an open position

Most spot venues take a buy's fee out of the coins it delivers (Binance reports `N`/`commissionAsset` = BTC on a BTCUSDT buy). A 1 BTC buy at 0.1% then leaves 0.999 BTC in the wallet.

`Position.Apply` (`src/Bytex.Core/Model/Positions/Position.cs:168-196`) adds the full `LastQty` to the position whatever currency the commission is in, so the position is 1.000 BTC. The engine's own contract says otherwise: `SpotSellable` (`src/Bytex.Core/Trading/SpotSellable.cs:7-9`) states "a spot position quantity is the coins that arrived, which is the fill minus a base-currency fee", and that leaving the fee as an open position stops the next entry.

What happens: `CloseAllPositions` sends a sell of 1.000; `OrderPolicy.TrimReducingQuantity` (`OrderPolicy.cs:1618`) trims it to the 0.999 BTC wallet; it fills; the position stays **Long 0.001** with 0 BTC in the wallet. That dust can never be sold (nothing to deliver, below any minimum), so the position never closes and flat-gated strategies never enter again.

Expected (by hand): held = 1.000 − 0.001 fee = 0.999; close sells 0.999; position 0.999 − 0.999 = 0, Flat.

Test: `BaseCurrencyFeeTests.A_spot_close_after_a_buy_fee_in_the_base_currency_leaves_the_position_flat` (tests/Bytex.Backtest.Tests), a backtest with a fee model that charges the received asset. On main:

```text
  Failed Bytex.Backtest.Tests.BaseCurrencyFeeTests.A_spot_close_after_a_buy_fee_in_the_base_currency_leaves_the_position_flat [279 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 0
Actual:   0.001
```

Related but different: #3554 (trim ignores Multiplier), #5415 (trim on hedge closes / buy-to-cover), #4043 (Binance spot emptied balance), #3485 (commission rounding), #1043 (quote cash negative when fees exceed proceeds).

### PR

## What and why

A spot buy whose commission is paid in the base currency now adds only the coins that arrived (fill less fee, in contracts) to the position, as `SpotSellable` already assumes. Before, the position was the gross fill, the close was trimmed to the wallet, and the fee was left behind as an open position that could not be sold. Only buys on non-inverse `CurrencyPair`s with a fee in the base currency change; quote, BNB and other fees are untouched.

Closes #ISSUE

## Tests

- New: `BaseCurrencyFeeTests.A_spot_close_after_a_buy_fee_in_the_base_currency_leaves_the_position_flat` fails on main (position left at 0.001) and passes with the fix.
- `OrderCoordinatorReconciliationTests.Venue_fills_use_the_quote_currency_and_keep_the_fee_asset_even_without_open_order_reports`: its synthetic position report now says 0.990, what the wallet holds after the 0.01 BTC fee (with 1.000 it showed a 0.01 difference and adopted a second position).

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

## reconcile-replaced-leg-trade

Branch: https://github.com/Sireadell/bytex/tree/sireadell-reconcile-replaced-leg-trade

PR title: fix(core): apply a reported trade on a leg a cancel-replace retired

### Issue

TITLE: Reconciliation drops a reported trade on the leg a cancel-replace retired, so the position goes to the external strategy

**What happens**

On an amend-by-replace venue (Binance spot `cancelReplace`, Bitget spot) a modify gives the order a new venue order id; the order keeps the old one in `VenueOrderIds` and the cache still finds the order by it. If the old leg traded and the stream never delivered that trade, a mass status reports it in `FillReports` under the old id (Binance `myTrades` has no client id).

`ReconcileMassStatus` finds the order by that id (`OrderCoordinator.cs:1299`), but `ReconcileTrade` (`OrderCoordinator.cs:1322`, new in 1.0.1) refuses any trade whose venue id is not the order's current one. The trade is dropped, and the position report then adopts the missing size under `StrategyId.External`. The same trade streamed live is applied (`HandleFill` has no such check).

**Example**

Buy 1.000 limit O-1, accepted as V-O-1, re-priced (now V-O-1-R), cancelled. V-O-1 had filled 0.400 (trade T-1). Venue position: long 0.400.
- Expected: O-1 filled 0.400 with T-1, and the strategy holds long 0.400 (the trade belongs to O-1's own leg).
- Actual: O-1 has no trades; the 0.400 is booked as an external position.

**Test**

`OrderCoordinatorReconciliationTests.A_reported_trade_on_the_leg_a_cancel_replace_retired_is_applied_to_the_order` (tests/Bytex.Core.Tests), on main 0cc833d:

```text
  Failed Bytex.Core.Tests.Engines.OrderCoordinatorReconciliationTests.A_reported_trade_on_the_leg_a_cancel_replace_retired_is_applied_to_the_order [128 ms]
  Error Message:
   Assert.Equal() Failure: Collections differ
                         ↓ (pos 0)
Expected: <generated>   [T-1]
Actual:   List<TradeId> []
```

Related but different: #5816 (a late streamed fill on the retired leg makes the old id current again), #3664 (Binance report quantity after a replace), #676 (trades of orders missing from open reports, fixed by the loop this goes through), #4422 (Released orders in the same loop).

### PR

## What and why

`ReconcileTrade` compared a fill report's venue order id with the order's current id only. After an amend-by-replace the trades of the leg it retired were dropped, and the position report handed that size to the external strategy. The check now accepts any venue id in the order's own history (`Order.VenueOrderIds`), which is what the cache already uses to find the order, and matches the streamed-fill path.

Closes #ISSUE

## Tests

`OrderCoordinatorReconciliationTests.A_reported_trade_on_the_leg_a_cancel_replace_retired_is_applied_to_the_order` fails without the fix (no trade applied, position external) and passes with it.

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

## exit-phase-exits

Branch: https://github.com/Sireadell/bytex/tree/sireadell-exit-phase-exits

PR title: fix(documents): cancel risk.exit's stop and target when its position closes

### Issue

TITLE: risk.exit in a phase leaves its stop and target working after another node closes the position and the phase is left

`risk.exit` only cancels the stop and target of a closed position from its own `Evaluate` (`Release`, RiskNodes.cs:392/407/414 on main). `OnPositionEvent` just sets `_pendingClosed` (RiskNodes.cs:200-203). A node in an inactive phase is not evaluated (DocumentStrategy.cs:925).

So when `risk.exit` sits in a management phase and another node closes the position (here `act.close`, with the documented pattern `manage → entry on closer:done`), the phase is left on that frame and `risk.exit` does not run again until `manage` is entered again, which is after the next entry has filled. Until then the previous trade's reduce-only stop and target stay working: through the whole flat stretch, and on the bar where the next position opens.

Expected: the exits go when their position goes (`act.close` took the whole position, so nothing is left for them to protect). Actual: on the random-walk fixture the first trade closes at 03:57, its stop and target are cancelled only at 04:39, one bar after the next position opened at 04:38.

Related but different: #1540 (same symptom only for risk.exit's own synchronous time stop, fixed inside `Manage`), #1542 (act.grid orders after leaving their phase), #3491 (validator, transition on a node outside its phase), #2103.

Test: `PhaseScopedExitTests.A_phase_scoped_risk_exit_cancels_its_stop_and_target_when_another_node_closes_the_position_and_the_phase_is_left`

```text
Failed Bytex.Documents.Tests.PhaseScopedExitTests.A_phase_scoped_risk_exit_cancels_its_stop_and_target_when_another_node_closes_the_position_and_the_phase_is_left [482 ms]
  Error Message:
   exit:stop,node:protect O-20250101-024600-001-001-2 of bx-market:v2/SIM/BTCUSDT-Doc-001 (closed 2025-01-01T03:57:00.0000000Z) was still working until 2025-01-01T04:39:00.0000000Z, after the next position bx-market:v2/SIM/BTCUSDT-Doc-001-2 opened at 2025-01-01T04:38:00.0000000Z
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 494 ms - Bytex.Documents.Tests.dll (net10.0)
```

### PR

## What and why

`risk.exit` cancelled the stop and target of a closed position only on its next frame. When the node is in a management phase and another node's close moves the document out of that phase, that frame comes only after the next entry, so the old exits stayed working while flat and when the next position opened. The node now cancels them when the `PositionClosed` event for its position arrives, and forgets their ids so the frame's `Release` doesn't cancel them a second time. The `closed` pulse and the log line are unchanged.

Closes #ISSUE

## Tests

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
  `PhaseScopedExitTests.A_phase_scoped_risk_exit_cancels_its_stop_and_target_when_another_node_closes_the_position_and_the_phase_is_left` fails on main and passes with the fix. `ExitBoundaryTests` (synchronous time stop: both exits cancelled once) still passes.
- [x] `dotnet build` is clean and `dotnet test` passes locally (tests/Bytex.Documents.Tests: 636/636)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (none)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (none)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## cap-working-entries

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cap-working-entries

PR title: fix(core): count working entries on flat instruments towards MaxOpenPositions

### Issue

TITLE: OrderPolicy MaxOpenPositions ignores an entry still working on a flat instrument, so two separate entries open two positions under a cap of one

`OrderPolicy.CheckCaps` counts the positions already open plus the new markets of the list being judged (`src/Bytex.Core/Engines/OrderPolicy.cs:939-944` on main). An entry that is already working at the venue (Accepted, or Submitted and not yet acknowledged) on an instrument the account is flat on is not counted, although it opens a position the moment it fills.

Example: `MaxOpenPositions = 1`, nothing open. A BTCUSDT limit buy is resting (Accepted). An ETHUSDT buy sent on its own then passes: positions = 0 + 0 new markets < 1. Both fill and the account holds 2 positions under a cap of 1.

Expected: the ETH buy is denied with `POSITION_CAP`, the same verdict the policy already gives when the same two orders arrive in one list (#640/#641 count earlier list orders as new markets). Live strategies submit entries one at a time, so the separate-order path is the common one. More of the same instrument (another BTC buy) must still go, since it adds to the one position the working entry opens.

Test: `OrderPolicyCapsTests.A_working_entry_on_a_flat_instrument_counts_towards_the_position_cap` (tests/Bytex.Core.Tests).

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyCapsTests.A_working_entry_on_a_flat_instrument_counts_towards_the_position_cap [7 ms]
  Error Message:
   Assert.Single() Failure: The collection contained 2 items
Collection: [SubmitOrder { ... Order = LimitOrder(BUY 0.010 bx-market:v2/BINANCE/BTCUSDT LIMIT GTC @ 50000.00, status=Initialized, client_order_id=O-BTC-2, ...) }, SubmitOrder { ... Order = LimitOrder(BUY 1.000 bx-market:v2/BINANCE/ETHUSDT LIMIT GTC @ 2500.00, status=Initialized, client_order_id=O-ETH, ...) }]
```

Related but different: #640 (same cap, orders within one list; fixed there only), #872 (working-order caps and unacknowledged orders, MaxWorkingOrders not MaxOpenPositions).

### PR

## What and why

`OrderPolicy.CheckCaps` now counts, towards `MaxOpenPositions`, every instrument the account is flat on that has a non-reduce-only order open or awaiting acknowledgement, alongside the new markets of the list being judged. An order on an instrument that already has such a working entry is not denied (it adds to the same future position). This makes a separate submission get the same verdict as the same orders in one list.

Closes #ISSUE

## Tests

`OrderPolicyCapsTests.A_working_entry_on_a_flat_instrument_counts_towards_the_position_cap` fails without the fix (ETH buy forwarded) and passes with it; it also checks that a second BTC buy still goes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

