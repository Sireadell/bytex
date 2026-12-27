# 7 more ByteX bugs ready to post (round D27i, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: exit-denied-stop, shutdown-close-rate, cap-held-orders, hedging-leg-tier, post-only-maker-fee-hold, reprice-missing-target-level, cross-market-trigger-tick. exit-denied-stop: name #2902 as related. shutdown-close-rate: name #2127/#2128 (loss-limit flatten only) as related. cap-held-orders: name #872/#873 as related; it touches OrderPolicy caps like cap-instrument-per-strategy and cap-working-entries, so rebase if they conflict. hedging-leg-tier: name #837 as related. reprice-missing-target-level: name #5463 as related. cross-market-trigger-tick: name Sireadell's #5359 as related (valuation, not this check). Held, branch pushed, do not post: sandbox-instrument-redefine (same 'keeps the start-up instrument' pattern as Sireadell's #5834/#5836).

---

## exit-denied-stop

Branch: https://github.com/Sireadell/bytex/tree/sireadell-exit-denied-stop

PR title: fix(documents): send risk.exit's stop again after the order policy denies it

### Issue

TITLE: risk.exit never sends its stop again after the order policy denies it, so a position filled while the node was halted stays unprotected after Resume

`risk.exit` sends its stop (and target) once, in `ExitNode.Attach` (`src/Bytex.Documents/Catalog/Types/RiskNodes.cs:521-533`). Nothing looks at that order again if it never reached the venue. `Manage` (`:681`, trail at `:713`) skips a stop that is not open, and `Resize` (`:657`) and `OnOrderEvent` (`:253`, modify rejections only) do the same. So a stop the order policy **denied** leaves `_stopOrder` pointing at a closed order, and the node goes on managing the position as if it were guarded.

The common way to get there: `TradingNode.Halt()` leaves resting orders alone, so an entry already at the venue fills while the node is halted. The stop risk.exit sends for that fill is denied `TRADING_HALTED`. After `Resume()` nothing sends it again. (A rate-limit denial does the same.) The restart path already handles this: `Resume` (`:496-499`) places a missing stop again, "because an unprotected position is the one thing this node exists to prevent".

Expected: long 1 @ 100, 4% stop = 96; node released before bar 3; bar 4 trades down to 90, so the stop fills and the position is flat.
Actual: the only stop is the denied one; the position is still open at 90.

Test: `ExitDeniedStopTests.Risk_exit_places_its_stop_again_after_the_first_one_was_denied_during_a_halt` (Bytex.Documents.Tests).

```text
[xUnit.net 00:00:01.18]     Bytex.Documents.Tests.ExitDeniedStopTests.Risk_exit_places_its_stop_again_after_the_first_one_was_denied_during_a_halt [FAIL]
  Failed Bytex.Documents.Tests.ExitDeniedStopTests.Risk_exit_places_its_stop_again_after_the_first_one_was_denied_during_a_halt [553 ms]
  Error Message:
   Assert.Contains() Failure: Filter not matched in collection
Collection: [MarketOrder(BUY 1.000000 bx-market:v2/SIM/BTCUSDT MARKET GTC, status=Filled, client_order_id=O-20250101-000100-001-001-1, venue_order_id=V-1, position_id=bx-market:v2/SIM/BTCUSDT-Guard-001, tags=[node:buy]), StopMarketOrder(SELL 1.000000 bx-market:v2/SIM/BTCUSDT STOPMARKET GTC trigger 96.00 [Default], status=Denied, client_order_id=O-20250101-000100-001-001-2, venue_order_id=None, position_id=None, tags=[exit:stop,node:guard])]
```

Related but different: #2902 (a rejected time-stop close is not retried; this is the protective stop/target), #5425 (emulated orders after a halt), #5464 (trail state on a rejected modify), #2910 (replacement refused after a resize rejection).

### PR

## What and why

`risk.exit` sent its stop and target once and never again if the order policy denied them, for example `TRADING_HALTED` while a host had the node halted and the entry filled anyway, or a rate limit. The node kept managing the position with nothing at the venue. `Manage` now sends a denied stop or target again on the next frame, at the level it already worked out. If the price has already passed the stop, it sends a reduce-only market close instead, because a stop placed through the market is refused or fills at once. Only `Denied` exits are sent again. A cancelled or venue-rejected exit is left as it was.

Closes #ISSUE

## Tests

- `ExitDeniedStopTests.Risk_exit_places_its_stop_again_after_the_first_one_was_denied_during_a_halt` fails on main (only a denied stop, position still open after the price falls through 96) and passes with the fix.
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

## shutdown-close-rate

Branch: https://github.com/Sireadell/bytex/tree/sireadell-shutdown-close-rate

PR title: fix(live): exempt stop, halt and flatten closes from the submit rate

### Issue

TITLE: Stop, halt and flatten closes are held to MaxOrderSubmitRate, so a node with more positions than the rate leaves the rest open

**What happens.** `ShutdownHelper.Flatten` (used by `closePositionsOnStop`, `Halt(closePositions: true)`, the control channel's `flatten` and `stop-strategy`, and the backtest's terminal close) sends each position's reduce-only market close through `Endpoints.OrderPolicyExecute` (`src/Bytex.Backtest/PaperShutdown.cs:76`). `OrderPolicy.HandleSubmitOrder` then checks the submit burst limit for it (`src/Bytex.Core/Engines/OrderPolicy.cs:467`). Once the closes reach `MaxOrderSubmitRate` within `OrderRateInterval`, every further close is denied with "Exceeded max order submit rate", and that position stays open after the stop or flatten. The counter is node-wide, so 11 positions across all strategies with the shipped live example's rate of 10 is enough.

The loss limit's own flatten already skips this limit (`emergencyClose`, the fix for #2127), so the two flattens disagree.

**Expected:** one close per open position, as with the loss-limit flatten. Derivation: rate 1 per second, two positions opened 2 s apart, flatten 2 s later: the window is empty, so the first close passes and is counted; the second, at the same instant, finds 1 >= 1 and is denied. Expected 2 closes, actual 1.

**Test:** `ShutdownHelperTests.Close_sends_one_close_per_position_despite_the_submit_rate` (tests/Bytex.Live.Tests).

```text
[xUnit.net 00:00:01.87]     Bytex.Live.Tests.ShutdownHelperTests.Close_sends_one_close_per_position_despite_the_submit_rate [FAIL]
  Failed Bytex.Live.Tests.ShutdownHelperTests.Close_sends_one_close_per_position_despite_the_submit_rate [61 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
  Stack Trace:
     at Bytex.Live.Tests.ShutdownHelperTests.Close_sends_one_close_per_position_despite_the_submit_rate() in tests/Bytex.Live.Tests/ShutdownHelperTests.cs:line 162
```

Related but different: #2127 (the same limit, loss-limit flatten only, fixed in 1.0.1), #171 (flatten while Halted), #3662 (Halt skips the position no strategy holds), #4418 (flatten misses in-flight orders).

### PR

## What and why

Stop, halt and flatten closes from `ShutdownHelper.Flatten` went through the ordinary submit burst limit, so once a node had more open positions than `MaxOrderSubmitRate` the extra closes were denied and those positions stayed open. The loss limit's flatten already skips that limit (#2127). `OrderPolicy.SubmitClose` now judges a reduce-only close for a position with every usual check except the burst limit, and `PaperShutdown` dispatches its closes through it. Anything that is not a reduce-only close for a position is judged as before. The new public member is added to `api/Bytex.Core.txt`.

Closes #ISSUE

## Tests

`ShutdownHelperTests.Close_sends_one_close_per_position_despite_the_submit_rate`: rate 1 per second, two positions, flatten. It fails on main (1 close of 2) and passes with the fix.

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

## cap-held-orders

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cap-held-orders

PR title: fix(core): count orders held for emulation towards the working-order caps

### Issue

TITLE: OrderPolicy working-order caps do not count orders held for emulation

`MaxWorkingOrdersPerInstrument` and `MaxWorkingOrders` are counted in `OrderPolicy.CheckCaps` (`src/Bytex.Core/Engines/OrderPolicy.cs:949-957` on main) from `Cache.OrdersOpenCount` plus orders still `Submitted`. An order held by `OrderCoordinator` for its `emulationTrigger` is `Emulated`, which is in neither set, so it uses no working slot. When its trigger is reached, `OrderCoordinator.Release` routes it straight to the venue without asking the caps again. With a cap of N, a strategy can hold any number of emulated stops plus N venue orders, and every held stop that triggers lands on the venue above the cap.

docs/concepts/risk.md: "The four caps are the ceiling on how much may be going at once".

Example: `MaxWorkingOrdersPerInstrument = 1`, one emulated buy stop held on BTCUSDT, then a limit buy on BTCUSDT is submitted.

Expected: denied `ORDER_CAP` (1 held + 0 open + 0 submitted = 1, which reaches a cap of 1; if allowed, the stop's release puts 2 working orders on the venue). Actual: forwarded. Same with `MaxWorkingOrders = 1` and the new order on ETHUSDT.

Test: `OrderPolicyCapsTests.Orders_held_for_emulation_already_use_working_capacity`

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyCapsTests.Orders_held_for_emulation_already_use_working_capacity(account: False) [25 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [SubmitOrder { ... MarketKey = bx-market:v2/BINANCE/BTCUSDT, ... Order = LimitOrder(BUY 0.010 bx-market:v2/BINANCE/BTCUSDT LIMIT GTC @ 50000.00, status=Initialized, client_order_id=B, ...) ... }]
Failed Bytex.Core.Tests.Engines.OrderPolicyCapsTests.Orders_held_for_emulation_already_use_working_capacity(account: True) [1 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [SubmitOrder { ... MarketKey = bx-market:v2/BINANCE/ETHUSDT, ... client_order_id=B, ... }]
```

Related but different: #872 (orders still `Submitted` were not counted; fixed for that state only), #5425 (held entries released after a halt: trading state, not caps), #5465 (released OTO children skip OrderPolicy).

### PR

## What and why

`OrderPolicy.CheckCaps` now counts orders held for emulation (`Cache.OrdersEmulated()`) towards `MaxWorkingOrdersPerInstrument` and `MaxWorkingOrders`, next to open and submitted orders. A held order is released to the venue without coming back through the caps, so it already takes a working slot.

Closes #ISSUE

## Tests

`OrderPolicyCapsTests.Orders_held_for_emulation_already_use_working_capacity` (per-instrument and account cap) fails without the fix. Core tests (2063) pass.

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

## hedging-leg-tier

Branch: https://github.com/Sireadell/bytex/tree/sireadell-hedging-leg-tier

PR title: fix(backtest): margin an addition to a hedging leg at the leg's final tier

### Issue

TITLE: Simulated hedging venue margins an addition to a leg at the order's own tier, so TieredMarginModel's higher tiers can be bypassed

With a `TieredMarginModel` on a venue with `OmsType.Hedging`, `SimulatedExchange.MarginRequirement` (`src/Bytex.Backtest/SimulatedExchange.cs:1379`) skips the "whole resulting position" branch that #837's fix added: the condition starts with `_config.OmsType != OmsType.Hedging`, so every hedging order is margined as `Initial(quantity, price)`. But once filled, `BuildMargins` (line 1659) margins each leg on its whole size. An order that adds to a leg it names gets in at the first tier, and the leg ends up in a tier the account cannot carry.

Reproduction: tiers `[0: 5% / 2.5%]`, `[100 000: 25% / 12.5%]`, 20x, 20 000 USDT, `OmsType.Hedging`, risk engine bypassed so the venue's own check is measured. Buy 1.5 BTC at 50 000, then buy 1.5 more naming that position.

Expected (from the tier table, same numbers as #837): the leg becomes 3 BTC = 150 000 notional, second tier, 25% = 37 500, i.e. 33 750 more than the 3 750 posted, against about 16 212 free. Refused, as it is on a netting venue.
Actual: margined alone at 75 000 x 5% = 3 750, filled. The leg's initial margin (37 500) is almost twice the balance.

Test: `MarginModelAgreementTests.Adding_to_a_hedging_leg_requires_the_tier_of_the_legs_final_size`

```text
Failed Bytex.Backtest.Tests.MarginModelAgreementTests.Adding_to_a_hedging_leg_requires_the_tier_of_the_legs_final_size [22 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
  Stack Trace:
     at Bytex.Backtest.Tests.MarginModelAgreementTests.Adding_to_a_hedging_leg_requires_the_tier_of_the_legs_final_size() in tests/Bytex.Backtest.Tests/MarginModelAgreementTests.cs:line 68
```

Related but different: #837 (same gap, netting venues, fixed there only); #5838 (closing a leg asks for new margin, opposite side); #4057 (OrderPolicy hedging margin by net); #2873 (reduce-only hedging exemption); #984 (legs netted).

### PR

## What and why

On a hedging venue `SimulatedExchange.MarginRequirement` never reached the tiered branch #837's fix added, so an order adding to a named leg was margined at its own tier while `BuildMargins` margins the whole leg. This finds the leg a fill would be applied to (same lookup `ApplyFillToAccount` uses, now shared as `AssignedPosition`/`FindLeg`) and, for a same-side addition under a `TieredMarginModel`, holds the tier increase of the whole leg. Orders that open a new leg or act on the opposite side are unchanged.

Closes #ISSUE

## Tests

`MarginModelAgreementTests.Adding_to_a_hedging_leg_requires_the_tier_of_the_legs_final_size` fails without the fix (the addition fills) and passes with it. Bytex.Backtest.Tests: 1004 passed, 0 failed.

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

## post-only-maker-fee-hold

Branch: https://github.com/Sireadell/bytex/tree/sireadell-post-only-maker-fee-hold

PR title: fix(backtest): hold the maker fee for a post-only cash buy

### Issue

TITLE: Simulated cash venue holds a post-only buy's commission at the taker rate, rejecting a post-only buy the account can pay

**What happens**

On a cash account `SimulatedExchange.Requirement` (src/Bytex.Backtest/SimulatedExchange.cs:1355 on main) adds the order's commission to what a buy must hold, always priced as `LiquiditySide.Taker`. A post-only limit order can never take: the matching engine refuses it when it would cross (OrderMatchingEngine.cs:658), cancels it when the market comes through it, and refuses a crossing amend (fixed for #847). Its fill is always the maker's, so holding the taker fee over-reserves.

OrderPolicy forwards the order (it needs 990 and 991 is free); the venue then rejects it.

**Expected vs actual** (spot BTCUSDT, maker 0.1 %, taker 0.2 %, 991 USDT free)

Post-only buy 10 @ 99.00, resting below the 100.10 ask:
- most it can cost: 10 x 99.00 = 990 plus maker fee 0.99 = 990.99 <= 991, so it should be accepted, fill as maker, and leave 0.01 USDT.
- venue holds 990 + taker fee 1.98 = 991.98 > 991, so it rejects with "insufficient balance".

Every resting post-only buy also locks the extra (taker - maker) fee, so a ladder of post-only bids sized to the balance loses its last rung.

**Test**: `CashAccountTests.A_post_only_buy_holds_the_maker_fee_it_can_only_be_charged`

```text
Assert.Empty() Failure: Collection was not empty
Collection: ["insufficient balance"]
  at Bytex.Backtest.Tests.CashAccountTests.A_post_only_buy_holds_the_maker_fee_it_can_only_be_charged() in tests/Bytex.Backtest.Tests/CashAccountTests.cs:line 194
```

Related but different: #847 (post-only amend filled as taker, fixed), #292 (untriggered post-only stop-limits), #1043 / PR #1044 (spot sale fees above proceeds), #835 (stop buy held at the ask).

### PR

## What and why

`SimulatedExchange.Requirement` priced a cash buy's commission hold at the taker rate for every order. A post-only order outside an auction is refused or cancelled rather than crossing, so its fill is always maker; the hold now uses the maker rate for it. A post-only buy the account can pay at the maker rate is no longer rejected as "insufficient balance", and resting post-only bids no longer lock the taker-maker difference. Auction (AtTheOpen/AtTheClose) orders keep the taker hold, since the engine skips the post-only cross check for them.

Closes #ISSUE

## Tests

- `CashAccountTests.A_post_only_buy_holds_the_maker_fee_it_can_only_be_charged`: 991 USDT, post-only buy 10 @ 99.00; fails on main with `["insufficient balance"]`, passes with the fix (filled as maker, 0.01 USDT left).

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

## reprice-missing-target-level

Branch: https://github.com/Sireadell/bytex/tree/sireadell-reprice-missing-target-level

PR title: fix(documents): keep a risk.exit level target when the wired level has no value at a reprice

### Issue

TITLE: risk.exit with target.unit=level cancels the working target on an averageEntry add when the wired targetLevel has no value on that frame

**What happens.** A `risk.exit` node has `target.unit = "level"`, `anchor = "averageEntry"`, and `targetLevel` wired to a level node. It places the target at the level. Then the level node has no value on one bar. Examples: `level.vwapBands` on the first bar of a new day, `ind.math` dividing by zero, a book side that is empty. `Evaluate` stores `_targetLevel = ctx.Dec("targetLevel")`, which is `null` (RiskNodes.cs:380). If the position is added to after that, `Reprice` → `Levels` computes `"level" => _targetLevel` (RiskNodes.cs:582) as null. `Reprice` then cancels the working target (RiskNodes.cs:617-622) and gives the reason "the recomputed target is no longer beyond the average". The target was not behind the average: there was no new value for it. The position is left with a stop and no target, and no later frame places one again.

**Expected vs actual.** Long 1 @ 100, target at level 130. On the next bar the level is wired but has no value. Add 1 @ 110: the average is (100 + 110) / 2 = 105, and 130 > 105, so the target should stay, resized to 2 @ 130. Actual: the target is cancelled.

Test: `ExitBoundaryTests.Average_entry_keeps_a_level_target_when_the_wired_level_has_no_value_on_the_last_frame`

```text
[xUnit.net 00:00:00.98]     Bytex.Documents.Tests.ExitBoundaryTests.Average_entry_keeps_a_level_target_when_the_wired_level_has_no_value_on_the_last_frame [FAIL]
  Error Message:
   Assert.DoesNotContain() Failure: Item found in collection
             ↓ (pos 0)
Collection: [LimitOrder(SELL 1.000000 bx-market:v2/SIM/BTCUSDT LIMIT GTC @ 130.00, status=Accepted, client_order_id=O-19700101-000000-001-001-2, venue_order_id=ack-O-19700101-000000-001-001-2, position_id=None, tags=[exit:target,node:probe])]
Found:      LimitOrder(SELL 1.000000 bx-market:v2/SIM/BTCUSDT LIMIT GTC @ 130.00, ...)
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1
```

Related but different: #154 (back-to-back modifies on an averageEntry reprice), #5463 (replacement after a refused amend drops the repriced levels), #339 (ATR trail distance read as 0), #2103 (exit fills for less than the position).

### PR

## What and why

Closes #ISSUE

With `target.unit = "level"`, `Levels` read the last frame's `targetLevel` as the only source of the target. A wired level with no value on that frame turned a repriced target into "none". `Reprice` then cancelled the working target, and the position kept only its stop. The level target now falls back to the target already in place (`_targetLevel ?? _target`). That target is still checked against the new average: one that is no longer beyond the average is still removed, as before. At the first attach `_target` is null, so nothing changes there.

## Tests

- `ExitBoundaryTests.Average_entry_keeps_a_level_target_when_the_wired_level_has_no_value_on_the_last_frame` fails without the fix: the target is cancelled. With the fix the target is resized to 2 @ 130.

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

## cross-market-trigger-tick

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cross-market-trigger-tick

PR title: fix(core): check a cross-market trigger against the instrument it watches

### Issue

TITLE: OrderPolicy checks a cross-market stop's trigger against the traded instrument's tick and price limits, so a valid ETH/BTC trigger on an ETH/USDT order is denied

An order held in the engine can watch another instrument for its trigger (`TriggerMarketKey`), for example buy ETH/USDT when ETH/BTC trades at 0.03125. The trigger is then an ETH/BTC price. It never goes to the ETH/USDT venue, because the engine releases a market or limit order when it is reached.

`OrderPolicy` still checks that trigger with `CheckPrice(instrument, trigger)`, where `instrument` is the traded one: `src/Bytex.Core/Engines/OrderPolicy.cs:679` (submit) and `:614` (modify).

Expected vs actual (ETH/USDT: 2 decimals, tick 0.01; ETH/BTC: 5 decimals, tick 0.00001; BTC/USDT max price 500000.00):
- Buy 1 ETH/USDT, stop watching ETH/BTC at 0.03125. 0.03125 is on the ETH/BTC tick, so it should be forwarded. It is denied with `PRICE_PRECISION: 5 > instrument price precision 2`.
- Moving that trigger to 0.03130 is refused the same way.
- Buy 1 ETH/BTC, stop watching BTC/USDT at 500000.01. That is above BTC/USDT's max price, so it should be denied `PRICE_EXCEEDS_MAX`. ETH/BTC has no max, so it is forwarded.

For a trader: any ratio or lead-lag stop (trade one instrument on another's price) whose trigger has more decimals, or a larger value, than the traded instrument allows can't be placed or moved at all.

Tests in `tests/Bytex.Core.Tests/Engines/OrderPolicyPreTradeTests.cs`:
`A_trigger_on_another_instrument_is_checked_against_that_instruments_tick_not_the_traded_one`, `Moving_a_trigger_on_another_instrument_is_checked_against_that_instruments_tick`, `A_trigger_on_another_instrument_is_held_to_that_instruments_price_limits`.

```text
  Failed Bytex.Core.Tests.Engines.OrderPolicyPreTradeTests.A_trigger_on_another_instrument_is_checked_against_that_instruments_tick_not_the_traded_one [88 ms]
   Assert.Empty() Failure: Collection was not empty
Collection: [OrderDenied { ... MarketKey = bx-market:v2/BINANCE/ETHUSDT, ClientOrderId = O-1, ... Reason = PRICE_PRECISION: 5 > instrument price precision 2 }]
  Failed Bytex.Core.Tests.Engines.OrderPolicyPreTradeTests.Moving_a_trigger_on_another_instrument_is_checked_against_that_instruments_tick [38 ms]
   Assert.Empty() Failure: Collection was not empty
Collection: [OrderModifyRejected { ... MarketKey = bx-market:v2/BINANCE/ETHUSDT, ClientOrderId = O-1, ... Reason = PRICE_PRECISION: 5 > instrument price precision 2 }]
  Failed Bytex.Core.Tests.Engines.OrderPolicyPreTradeTests.A_trigger_on_another_instrument_is_held_to_that_instruments_price_limits [11 ms]
   Assert.Empty() Failure: Collection was not empty
Collection: [SubmitOrder { ... MarketKey = bx-market:v2/BINANCE/ETHBTC, ... Order = StopMarketOrder(BUY 1.000 bx-market:v2/BINANCE/ETHBTC STOPMARKET GTC trigger 500000.01 [Default], status=Initialized, ...) ... }]
Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3
```

Related but different: #5359 (the same orders are valued at the trigger price in the notional, cash and margin checks; this one is the price-rule check of the trigger itself), #164 (the coordinator indexed held orders by MarketKey), #4060 (activation price of trailing stops not checked at all).

### PR

## What and why

A held order that watches another instrument (`TriggerMarketKey`) has its trigger in that instrument's prices. `OrderPolicy` checked it against the traded instrument's precision, tick and min/max price, so a valid ETH/BTC trigger on an ETH/USDT order was denied (and its modify refused), while a trigger outside the watched instrument's limits passed. Submit and modify now check the trigger with a new private `CheckTriggerPrice`: against the watched instrument when it is in the cache, and only for being positive when it is not. Orders that trigger on their own instrument are checked exactly as before. The limit price of a stop-limit still goes to the traded instrument's rules, since that is the price the venue gets.

Closes #ISSUE

## Tests

Three new tests in `tests/Bytex.Core.Tests/Engines/OrderPolicyPreTradeTests.cs` fail without the fix: `A_trigger_on_another_instrument_is_checked_against_that_instruments_tick_not_the_traded_one`, `Moving_a_trigger_on_another_instrument_is_checked_against_that_instruments_tick`, `A_trigger_on_another_instrument_is_held_to_that_instruments_price_limits`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (none: private method only)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (none)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

