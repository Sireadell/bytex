# 3 more ByteX bugs ready to post (round D27k, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: modify-overtake-routed, crossed-resting-depth, held-take-profit-bar-move. modify-overtake-routed: name #5824/#5825 and #184 as related. crossed-resting-depth: name #3622 and #3093 as related. held-take-profit-bar-move: name #2123 as related (same case for the stop leg, fixed by a different check). Held, branch pushed, do not post: self-transition-reentry (near Sireadell's phase re-entry pattern).

---

## modify-overtake-routed

Branch: https://github.com/Sireadell/bytex/tree/sireadell-modify-overtake-routed

PR title: fix(core): keep an in-flight order routed when its amend or cancel is refused

### Issue

TITLE: A cancel sent after an amend overtook its order is applied locally only, so the venue keeps working the "cancelled" order

With insert latency longer than update latency, a modify sent right after a submit reaches the venue first and is refused ("order not open at venue"). `OrderCoordinator.HandleOrderEvent` (src/Bytex.Core/Engines/OrderCoordinator.cs:901) removes the order from `_routed` on any event, this refusal included. The order is still `Initialized` (the backtest raises `OrderSubmitted` on arrival), so a later cancel takes the local branch in `PrepareCancel` (line 505: `IsActiveLocal && !_routed.Contains`): `OrderCanceled` is published and nothing is sent. The order then reaches the venue and rests there; its `Submitted`/`Accepted` events are dropped as invalid transitions on a Canceled order.

Expected: the cancel goes to the venue (refused, owed, re-sent on acceptance, as #184/#2575's cancel-on-arrival path already does), and the order is gone.
Actual: strategy sees Canceled, the venue holds the order and its cash. Spot, 150 USDT, insert 500 ms, update 0, cancel 100 ms: buy 1 @ 99 at 1000, modify at 1010, cancel at 1020. A second buy 1 @ 99 at 2500 is denied: 150 - 99 - 0.198 held = 50.802 free.

Test: `LatencyModelTests.A_cancel_sent_after_a_modify_overtook_the_order_still_reaches_the_venue`

```text
Failed Bytex.Backtest.Tests.LatencyModelTests.A_cancel_sent_after_a_modify_overtook_the_order_still_reaches_the_venue [287 ms]
  Error Message:
   second order Denied (INSUFFICIENT_BALANCE: 99.00000000 USDT required, 50.80200000 USDT free); the venue holds 1 order(s)
```

Related but different: #184 (cancel-on-arrival ordering and Reset leaks), #2575 (owed cancel's client), #4555 (dormant OTO children marked routed), #5824 (cancel-all overtaking an order).

### PR

## What and why

A modify or cancel can reach the venue before the order it names, and the venue refuses it. `HandleOrderEvent` treated that refusal as the venue answering for the order and dropped it from `_routed`, so a later cancel closed the order locally while the venue went on to work it. A refused modify or cancel no longer clears `_routed`; every other event still does.

Closes #ISSUE

## Tests

`LatencyModelTests.A_cancel_sent_after_a_modify_overtook_the_order_still_reaches_the_venue` fails without the fix (second order denied, venue still holds the cancelled order) and passes with it.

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

## crossed-resting-depth

Branch: https://github.com/Sireadell/bytex/tree/sireadell-crossed-resting-depth

PR title: fix(backtest): fill a resting limit from every book level that crosses it

### Issue

TITLE: Backtest: a book update that crosses a resting limit by several levels fills it from the best level only

A resting limit order that a depth update crosses is filled only from the best opposite level, even when more levels sit at or inside its price.

`OrderMatchingEngine.MatchLimit` (src/Bytex.Backtest/OrderMatchingEngine.cs:1196-1200 on main) calls `Fill(order, limitPrice, Maker)`. With no print, `PoolFor` (541-557) picks the Ask/Bid pool and `Offered` (569-570) bounds it by `LeftAt(best price, best size)`: the top level only. The same order arriving now goes through `Take`, which walks `Reachable(order, limit)` over every level up to its price.

Repro: quote 100/101, rest buy 3 @ 100.02. The next book offers 1 unit at each of 100.00, 100.01, 100.02.
- Expected: 3 filled at 100.02. All three asks are at or below the bid; a venue would have matched each of them against it, and a buy limit at 100.02 sent on that book takes all three (BookMatchingTests.A_limit_order_takes_no_further_than_its_own_price).
- Actual: 1 filled, PartiallyFilled. The rest waits for later books, and a market order on the same book can take the depth the bid should have had. Sells mirror this.

Tests: BookMatchingTests.A_resting_bid_the_book_crosses_by_several_levels_fills_from_all_of_them, A_resting_offer_..., A_crossed_resting_order_leaves_the_depth_it_took_for_the_next_order.

```text
  Failed Bytex.Backtest.Tests.BookMatchingTests.A_resting_bid_the_book_crosses_by_several_levels_fills_from_all_of_them [15 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 3.000
Actual:   1.000
  Failed Bytex.Backtest.Tests.BookMatchingTests.A_resting_offer_the_book_crosses_by_several_levels_fills_from_all_of_them [30 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 3.000
Actual:   1.000
  Failed Bytex.Backtest.Tests.BookMatchingTests.A_crossed_resting_order_leaves_the_depth_it_took_for_the_next_order [16 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 2.000
Actual:   1.000
Failed!  - Failed:     3, Passed:    20, Skipped:     0, Total:    23
```

Related but different: #3622 (crossing quote bounded by an old print's size), #3093 (which resting order goes first across prices), #2137 (crossing remainder filled at its own limit), #688 (maker and taker sharing liquidity), #1051 (half-applied delta books).

### PR

## What and why

A resting limit that a book update crosses now fills from every level at or inside its price, at its own price (maker), the same depth `Take` gives an order arriving on that book. Those levels are reserved in `_takenAtLevel` before the fill is published and any unused part is released after, so a later order on the same book can't take them again. Bars, prints, `WholeFills` and books without depth keep the old path.

Closes #ISSUE

## Tests

Three new tests in `BookMatchingTests` (bid, offer, depth left for the next order). All three fail on main and pass with the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally (Bytex.Backtest.Tests 1006/1006; Bytex.Live.Tests Sandbox filter 66/66)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (n/a: private method only)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (n/a)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## held-take-profit-bar-move

Branch: https://github.com/Sireadell/bytex/tree/sireadell-held-take-profit-bar-move

PR title: fix(backtest): let a held take-profit rest through its entry's bar move

### Issue

TITLE: A bracket's take-profit is rejected, or filled at the bar's extreme as a taker, when the entry's bar move carries through it

**Reproduce:** spot, market at 100. Bracket: buy stop-limit entry (trigger 101.00, limit 101.50), stop 95.00, take-profit 103.00 (default `takeProfitPostOnly: true`). Next bar: open 100.00, high 105.00, low 99.50, close 104.00, default `OhlcPath`.

**Actual:** the entry fills at 101.00 on the leg up, then the take-profit, already `Accepted`, becomes `Rejected` ("post-only order would have crossed the book"). The position stays open with only its stop. With `takeProfitPostOnly: false` it fills at 105.00 as a taker instead.

**Expected:** sold at 103.00 as a maker, stop cancelled, flat. Derivation: the price moved continuously 99.50 -> 105.00; after the 101.00 entry fill the take-profit rests at 103.00 and the same move reaches it before the high. `TickSizePath` already gives exactly this (103.00, Maker).

**Cause:** `HandleContingencyOnFill` (src/Bytex.Backtest/SimulatedExchange.cs:1202) releases the leg while the engine sits at the anchor (105.00). `SubmitOrder` (src/Bytex.Backtest/OrderMatchingEngine.cs:658-660) applies the post-only crossing check to it, and line 719 matches it as an arriving taker. #2123 exempted the held *stop* from the stop-at-market rejection (line 664) but not the take-profit from these two.

**Test:** `ContingentOrderTests.A_held_take_profit_rests_when_the_entry_move_carries_through_it`

```text
Failed ...A_held_take_profit_rests_when_the_entry_move_carries_through_it(mode: OhlcPath, postOnly: True)
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Rejected
Failed ...A_held_take_profit_rests_when_the_entry_move_carries_through_it(mode: OhlcPath, postOnly: False)
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 103.00
Actual:   105.00
Failed!  - Failed:     2, Passed:     2, Skipped:     0, Total:     4
```

Related but different: #2123 (same situation for the stop leg, fixed), #293 (post-only at trigger time for conditional orders), #847.

### PR

## What and why

A bracket exit released by its entry's fill in the middle of a bar's path starts work at the anchor the move reached, which is past the price the entry filled at. A take-profit the move carried through was refused as a post-only crossing (leaving the position with only its stop) or, without post-only, filled at the bar's extreme as a taker. A held leg released during a continuous move now skips the arrival post-only check and is matched as a resting order, so it fills at its limit as a maker, the same as `TickSizePath`. Quotes, trades, gaps at the open and ordinary submissions are unchanged. Twin of the stop-leg fix for #2123.

Closes #ISSUE

## Tests

`ContingentOrderTests.A_held_take_profit_rests_when_the_entry_move_carries_through_it` (OhlcPath and TickSizePath, post-only on and off): the two OhlcPath cases fail without the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

