# 4 more ByteX bugs ready to post (round 18, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 20, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 20.

Posting order: gated-pulses, restore-dormant-trailing-stop, sandbox-cached-quote, depth-snapshot-queue. The four touch different files and do not conflict. depth-snapshot-queue is the multi-level twin of #1262 (L1 only); name #1262 as related.

---

## gated-pulses

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gated-pulses

PR title: fix(documents): keep a pulse a pulse through flow.gate

### Issue

TITLE: flow.gate turns a pulse into a level, so a gated every-bar timer places one order instead of one per tick

Since 1.0.1 (the fix for #1526), an action or `flow.counter` wired straight to a pulse output counts every pulse, and edge detection only applies to boolean levels. `Edge.Rising(ctx, input)` (src/Bytex.Documents/Runtime/NodeBase.cs:81) decides this with `ctx.IsPulse`, which only knows the output ports declared `ValueKind.Pulse` (DocumentStrategy.cs:331-334).

`flow.gate` ("Passes the input only while enabled") declares its `out` as `Bool` (FlowNodes.cs:68). A pulse that passes through a gate therefore reaches the next node as a level. Two pulses on back-to-back bars look like one long true, and only the first one counts.

Repro: `flow.timer` (everyBars 1, fireImmediately true) goes to `gate:in`, an always-true `cond.compare` goes to `gate:enable`, and `gate:out` goes to `flow.counter:increment` and to an `act.order` trigger. The backtest has 5 bars.

Expected: the timer ticks on all 5 bars and the gate is open on all of them. The gate passes 5 pulses, so you get 5 fills and a count of 5, the same as wiring the timer directly (`Consecutive_pulses_reach_both_actions_and_counters`).
Actual: 1 fill, and the count is 1.

Test: `DocumentFrameTests.A_gate_passes_each_consecutive_pulse`

```text
  Failed Bytex.Documents.Tests.DocumentFrameTests.A_gate_passes_each_consecutive_pulse [366 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 5
Actual:   1
  Stack Trace:
     at Bytex.Documents.Tests.DocumentFrameTests.A_gate_passes_each_consecutive_pulse() in tests/Bytex.Documents.Tests/DocumentFrameTests.cs:line 92
```

Related but different: #1526 and #1527 fixed pulses wired straight from a pulse port. #458 adds a Bool-to-pulse node. This issue is about a pulse that loses its pulse meaning on the way through a gate.

### PR

## What and why

`flow.gate` passes its input through, but its output is declared `Bool`. The runtime's pulse check (`Frame.Pulses`, used by `Edge.Rising`) therefore treats a gated pulse as a level, and consecutive pulses collapse into one rising edge. While building the pulse set in `OnStart`, the runtime now also marks a gate's `out` as a pulse when the gate's `in` is wired from a pulse. Plan nodes come in graph order, so the upstream source is already known at that point. A gate fed by a boolean level is unchanged.

Closes #ISSUE

## Tests

`DocumentFrameTests.A_gate_passes_each_consecutive_pulse` fails on main (count 1, expected 5) and passes with the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

Bytex.Documents.Tests (Debug): Passed 636, Failed 0.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## restore-dormant-trailing-stop

Branch: https://github.com/Sireadell/bytex/tree/sireadell-restore-dormant-trailing-stop

PR title: fix(backtest): restore a trailing stop that is still waiting for activation

### Issue

TITLE: A trailing stop still waiting for its activation price cannot be restored: RestoreOrder throws

A trailing stop submitted with an `activationPrice` stays dormant, with no trigger price, until the market reaches the activation price (`InitializeTrailing`, src/Bytex.Backtest/OrderMatchingEngine.cs:1707 on main). If the venue is restarted while the order waits, `SimulatedExchange.RestoreOrder` fails. `OrderMatchingEngine.PutBack` (OrderMatchingEngine.cs:748) throws for any trailing order whose `TriggerPrice` is null, without checking whether the order simply has not activated yet. The durable sandbox restore (`SimulatedExchange.RestoreDurableState`, SimulatedExchangeSnapshot.cs:93) captures such an order as open and then hits the same throw.

Example: sell trailing stop, offset 1.00, activation 105.00, bid at 100 then 103 (still dormant). Reset and restore it, then bid 104, 106, 104.90.

- Expected: the order keeps waiting at 104, activates at 106 with its stop at 106 - 1.00 = 105.00, and fills at 104.90 at t=3500 ms. That is what the same order does without the restart (`Trailing_stop_starts_trailing_from_the_price_that_activated_it`).
- Actual: `RestoreOrder` throws and the order is lost from the venue.

Test: `VenueRecoveryTests.A_restored_trailing_stop_still_waits_for_its_activation_price`

```text
Assert.Null() Failure: Value is not null
Expected: null
Actual:   System.ArgumentException: A TrailingStopMarket order can only be restored with the trigger price it had reached; without it the trail would start again from today's price. (Parameter 'order')
   at Bytex.Backtest.OrderMatchingEngine.PutBack(Order order, VenueOrderId venueOrderId) in src/Bytex.Backtest/OrderMatchingEngine.cs:line 750
   at Bytex.Backtest.OrderMatchingEngine.RestoreOrder(Order order, VenueOrderId venueOrderId) in src/Bytex.Backtest/OrderMatchingEngine.cs:line 731
   at Bytex.Backtest.SimulatedExchange.RestoreOrder(Order order, VenueOrderId venueOrderId, IReadOnlyList`1 linkedOrderIds) in src/Bytex.Backtest/SimulatedExchange.cs:line 375
```

Related but different: #662 (restored stop limits losing their triggered state, now handled in PutBack), #787 (a restored trailing stop-limit losing its limit offset), #660 (ModifyOrder triggering an unactivated trailing stop).

### PR

## What and why

`OrderMatchingEngine.PutBack` refused every trailing order without a trigger price. A trailing stop that is still waiting for its activation price has no trigger yet, so it could not be restored after a venue restart or from a durable sandbox snapshot. Such an order now goes back into the pending-activation set, so it stays dormant and starts trailing from the price that activates it, just as it would without the restart. A trailing order with no trigger and no activation price is still refused.

Closes #ISSUE

## Tests

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

`VenueRecoveryTests.A_restored_trailing_stop_still_waits_for_its_activation_price` fails on main with the `ArgumentException` from `PutBack` and passes with the fix. tests/Bytex.Backtest.Tests: 1004 passed, 0 failed.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## sandbox-cached-quote

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sandbox-cached-quote

PR title: fix(live): seed a quote-only sandbox venue from the cached quote at connect

### Issue

TITLE: Sandbox venue with matchAgainstBook false ignores the quote cached before it connects, so a market order is rejected while Matching() says Quotes

**What happens**

In 1.0.1, `SandboxExecutionClient.ActivateMarket` (src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:458-474 on main) seeds the simulated venue from market data that is already cached when the venue connects or registers an instrument. The whole block sits under `if (_config.MatchAgainstBook && !RecoveryCloseOnly)` (line 461). The quote fallback (`else if (CurrentQuote(...)) _exchange.ProcessQuoteTick(quote)`) is inside it, so a venue configured with `MatchAgainstBook = false` never gets the cached quote.

`Against()` (line 225-234) still reports `MatchingAgainst.Quotes` for that instrument, because it reads the same cached quote. So the venue says it matches against quotes, but the matching engine has no price.

**Expected vs actual**

A quote 29,999 / 30,000 is cached, then the venue connects with `MatchAgainstBook = false`. Matching() reports Quotes, so a market buy of 0.5 should fill at the ask, 30,000. The same setup with `MatchAgainstBook = true` (no book yet) does fill at 30,000. With `false` the order is rejected ("no market price available", OrderMatchingEngine.cs:1243) until another quote arrives.

**Test**

`SandboxExecutionClientTests.A_quote_cached_before_connecting_fills_a_market_order_whether_or_not_the_venue_uses_the_book` (theory, true/false). On main:

```text
Failed Bytex.Live.Tests.Sandbox.SandboxExecutionClientTests.A_quote_cached_before_connecting_fills_a_market_order_whether_or_not_the_venue_uses_the_book(matchAgainstBook: False) [229 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Rejected
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2
```

Related but different: #829 (resting orders dropped on republish), #94 (bar topic), #2247 (latency timer).

### PR

## What and why

`ActivateMarket` seeded a sandbox venue from cached market data only when `MatchAgainstBook` was on. The quote fallback sat inside that check, so a venue set to match against quotes started with no price and rejected market orders, while `Matching()` reported Quotes. The fix keeps the recovery-close early return, uses the book only when the venue matches against it, and otherwise seeds from the cached quote.

Closes #ISSUE

## Tests

`SandboxExecutionClientTests.A_quote_cached_before_connecting_fills_a_market_order_whether_or_not_the_venue_uses_the_book` caches a quote, connects with `MatchAgainstBook` true and false, and checks a market buy fills at the ask. The `false` case fails without the fix (Rejected). Whole `tests/Bytex.Live.Tests` passes: 430 passed, 10 skipped, 0 failed.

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

## depth-snapshot-queue

Branch: https://github.com/Sireadell/bytex/tree/sireadell-depth-snapshot-queue

PR title: fix(core): keep queue ahead for orders beyond a depth snapshot's levels

### Issue

TITLE: OwnOrderBook moves a resting order to the front of the queue when a depth snapshot's levels stop short of its price

`OrderBook.Apply(OrderBookDepth)` (src/Bytex.Core/Model/Data/OrderBook.cs:102-126) clears the book and keeps only the levels in the snapshot, so a 10- or 25-level depth feed leaves a book that shows nothing past its worst level. `OwnOrderBook.Observe` (src/Bytex.Core/Model/Orders/OwnOrderBook.cs:164) then does `Ahead = Math.Min(Ahead, book.SizeAt(side, price))`. For an order priced past the snapshot's worst level, `SizeAt` returns 0, so its queue ahead becomes 0. It can never grow back. `MarketDataService` observes every `OrderBookDepth`, and the backtest's `OrderMatchingEngine.ProcessBook` observes the same book, so a deep resting limit is later filled as if it were first in the queue.

1.0.1 fixed this for L1 books (#1262 / #1263, line 157: skip prices behind the touch). A depth-limited L2 snapshot is the same case with N levels, and it is not covered.

Example: a two-level feed shows bids 49,000 and 48,999 (5 each). A buy rests at 48,999, so 5 is ahead. The next snapshot shows bids 49,001 and 49,000. It says nothing about 48,999.
- Expected: still 5 ahead. The class itself says an order is "never further forward than the data proves".
- Actual: 0 ahead.

Test: `CacheOwnOrderBookTests.A_depth_snapshot_that_stops_short_of_the_price_does_not_move_the_order_forwards`

```text
Failed Bytex.Core.Tests.Caching.CacheOwnOrderBookTests.A_depth_snapshot_that_stops_short_of_the_price_does_not_move_the_order_forwards [9 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 5
Actual:   0
```

Related but different: #1262 (L1 only), #1260 and #1051 (a delta batch with a leading Clear observed half-applied), #1453 (a print counted twice).

### PR

## What and why

Closes #ISSUE

The book now records how far a depth snapshot reached on each side: its worst bid and worst ask. `Apply` on a delta, a quote or `Clear` resets that record. `OwnOrderBook.Observe` skips an order priced beyond what the snapshot reached, as it already does behind the touch on L1. A snapshot that reaches past the price and shows nothing there still moves the order forward. Books built from deltas behave as before. The new member is internal, so the API surface does not change.

## Tests

- `CacheOwnOrderBookTests.A_depth_snapshot_that_stops_short_of_the_price_does_not_move_the_order_forwards` fails without the fix (Expected 5, Actual 0). It also checks that a snapshot reaching past the price with no level there still sets the queue ahead to 0.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

