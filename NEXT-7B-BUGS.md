# 7 more ByteX bugs ready to post (round 12 drafts)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main a0e400c. Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on main on Dec 18.

Posting order: cross-phase-reentry, kraken-futures-book-reconnect, market-walk-hold, okx-connected-both-sockets, stop-amend-through-market, kraken-futures-trade-snapshot, candle-series-combined-names (last two repeat a pattern already filed elsewhere: #1924 for Hyperliquid, #1816 for documents).

---

## cross-phase-reentry

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cross-phase-reentry

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-cross-phase-reentry?expand=1

### Issue

TITLE: cond.cross in a phase fires on the first bar after the phase is entered again, though nothing crossed on that bar

`cond.cross` keeps the side of the reference that the value was on the last time it was evaluated (`_previousSign`, `src/Bytex.Documents/Catalog/Types/ConditionNodes.cs:231-275` on a0e400c). A node that belongs to a phase is skipped while that phase is inactive (`DocumentStrategy.EvaluateFrame`, `DocumentStrategy.cs:853`). `CrossNode` is not `IPhaseAware`, so when the phase is entered again it compares the first bar with a side it saw before the phase was left, any number of bars earlier.

Example: the close is checked against a pinned 100, direction `above`, in phase `watch`.

| bar | close | phase |
| --- | ---: | --- |
| 1-2 | 90 | watch (leaves after bar 2) |
| 3-4 | 150 | away (comes back after bar 4) |
| 5-6 | 150 | watch |
| 7 | 90 | watch |
| 8 | 150 | watch |

The descriptor says the node "fires on the bar where the value goes from at or below the reference to above it". Bar 5 goes from 150 to 150, so the only crossing the node can report is bar 8 (90 to 150). The node fires on bar 5 as well, and an `act.order` wired to it buys there.

This is the same kind of fault as #2164 (holdFor) and #2166 (session open). It hits any document that keeps a cross in an entry phase, like the shipped `breakout-retest.json`.

Test: `CrossPhaseTests.A_cross_does_not_fire_on_entering_its_phase_when_the_value_did_not_cross_on_that_bar` in `tests/Bytex.Documents.Tests/CrossPhaseTests.cs`.

```text
Failed Bytex.Documents.Tests.CrossPhaseTests.A_cross_does_not_fire_on_entering_its_phase_when_the_value_did_not_cross_on_that_bar [417 ms]
  Error Message:
   Assert.Equal() Failure: Collections differ
           ↓ (pos 0)
Expected: [8]
Actual:   [5, 8]
           ↑ (pos 0)
```

Suggested fix: make `CrossNode` `IPhaseAware` and forget the remembered side in `OnPhaseEntered`. A crossing then needs two bars the node actually saw. A cross outside every phase does not change.

### PR

## What and why

Closes #ISSUE

`cond.cross` remembers which side of the reference the value was on when it was last evaluated. A node in a phase is not evaluated while that phase is inactive. So on the first bar after the phase is entered again, the node compared that bar with a side from before the phase was left. It then reported a crossing on a bar where the value had not crossed anything, and an order wired to it was sent.

`CrossNode` now implements `IPhaseAware` and forgets the remembered side in `OnPhaseEntered`. A crossing needs two bars the node saw. This is the same approach as for `cond.holdFor` (#2164). A cross that is in no phase does not change. The shipped examples and the reference backtests give the same results.

## Tests

`CrossPhaseTests.A_cross_does_not_fire_on_entering_its_phase_when_the_value_did_not_cross_on_that_bar` runs written bars through a phased document. Without the fix it reports crossings on bars 5 and 8. With the fix it reports bar 8 only, the one bar where the close goes from below 100 to above it while the node is watching. Full `Bytex.Documents.Tests`: 434 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## kraken-futures-book-reconnect

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-futures-book-reconnect

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-kraken-futures-book-reconnect?expand=1

### Issue

TITLE: KrakenFuturesDataClient applies a book delta to the pre-drop book after a reconnect and publishes a stale quote

## What happens

`KrakenFuturesDataClient` keeps one book per contract in `_books`. When the public socket drops and reconnects, `OnConnected` (`src/Bytex.Adapters.Kraken/KrakenFuturesDataClient.cs:123-140` at `a0e400c`) resubscribes every feed but leaves `_books` as it was.

`HandleBookDelta` (`:462-490`) drops a delta only when no book is held (`:473`), which is how a delta that arrives before the snapshot is meant to be ignored (`docs/integrations/kraken.md:343-345`: "a delta that arrives before the snapshot is dropped rather than used to build a book out of whichever levels moved"). After a reconnect a book is always held, so a delta that arrives on the new connection before its `book_snapshot` is applied to the book as it stood when the socket dropped, and a quote is published from it. Nothing that happened while the socket was down is in that book.

## Expected vs actual

PF_XBTUSD book subscribed, recorded `FuturesBookSnapshot` received (bid 83998, asks 83999 / 84001 / 84003). The socket drops and reconnects; on the new connection the venue sends the delta removing the 83999 ask, then a new snapshot (the same recorded one).

- Expected (per the doc above): the delta is dropped and the first quote is the new snapshot's, 83998 / 83999.
- Actual: the delta is applied to the old book and a quote 83998 / 84001 is published first.

## Test

`KrakenDataClientTests.After_a_reconnect_a_futures_book_delta_before_the_new_snapshot_is_dropped_too` in `tests/Bytex.Adapters.Tests/Kraken/KrakenDataClientTests.cs`:

```text
  Failed Bytex.Adapters.Tests.Kraken.KrakenDataClientTests.After_a_reconnect_a_futures_book_delta_before_the_new_snapshot_is_dropped_too [1 s]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 83999
Actual:   84001
```

## Fix

Clear `_books` when the socket reconnects, before resubscribing, so the new connection starts from its own snapshot.

### PR

## What and why

`KrakenFuturesDataClient` kept the held futures book across a reconnect. A delta arriving on the new connection before its `book_snapshot` was then applied to the pre-drop book, and a quote built from levels that may have gone was published. The client already drops a delta that comes before the first snapshot; the reconnect handler now clears the held books before resubscribing, so the same rule holds on every connection.

Closes #ISSUE

## Tests

`KrakenDataClientTests.After_a_reconnect_a_futures_book_delta_before_the_new_snapshot_is_dropped_too` subscribes the book, receives a snapshot, drops the socket and sends a delta and then a snapshot on the new session. Without the fix the first quote's ask is the old book's 84001 instead of the new snapshot's 83999. Full `Bytex.Adapters.Tests` passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## market-walk-hold

Branch: https://github.com/Sireadell/bytex/tree/sireadell-market-walk-hold

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-market-walk-hold?expand=1

### Issue

TITLE: Cash account goes below zero when a market buy walks a book the balance cannot pay for

On a cash account the simulated venue decides whether a buy is affordable (and what it holds) in `SimulatedExchange.Requirement`, src/Bytex.Backtest/SimulatedExchange.cs:1085. A market order has no price, so it is priced at the best ask times its size. With book data the order then walks the book (`OrderMatchingEngine.Take`, src/Bytex.Backtest/OrderMatchingEngine.cs:1027) and pays each deeper level's price. The order is let through on the touch price and spends more than that, so the quote balance ends up negative. docs/concepts/backtesting.md says an order the free balance cannot cover is rejected with `insufficient balance`. A cash account should never go below zero.

Reproduction: spot, cash, 300 USDT, zero fees, asks of 1 unit at 100.00, 100.01 and 100.02, market buy of 3.

- Cost of the walk: 100.00 + 100.01 + 100.02 = 300.03 USDT, which is more than the 300 USDT held.
- Expected: `Rejected` with "insufficient balance", balance stays 300.
- Actual: accepted at the touch price (3 x 100.00 = 300.00), filled at all three levels, USDT balance -0.03.

Test: `BookMatchingTests.A_cash_market_buy_is_judged_on_what_the_levels_it_walks_cost` (tests/Bytex.Backtest.Tests/BookMatchingTests.cs).

```text
  Error Message:
   USDT balance -0.03000 after Initialized,Submitted,Accepted,Filled,Filled,Filled
```

### PR

## What and why

`SimulatedExchange.Requirement` priced a cash market buy at the best ask times its size. With book data the order walks the book and pays each deeper level, so an order the balance could not cover was accepted and took the quote balance below zero.

When the engine would walk a book for the order (not `WholeFills`, not bar data, a book present), the requirement now adds up the levels the order would take at their own prices, with each level's commission, up to the order's size. The engine shows those levels through a new `internal` `OrderMatchingEngine.LevelsAMarketOrderWouldTake`, which makes the same choice as `Take`, so nothing is added to the public surface. Limit, stop and quote-quantity orders, sells, margin accounts and runs without a book keep their old pricing.

Closes #ISSUE

## Tests

- New `BookMatchingTests.A_cash_market_buy_is_judged_on_what_the_levels_it_walks_cost`: 300 USDT, no fees, asks 1 @ 100.00 / 100.01 / 100.02, buy 3, which costs 300.03. Without the fix the order fills and leaves USDT at -0.03. With the fix it is rejected with "insufficient balance".
- New `BookMatchingTests.A_cash_market_buy_that_can_pay_for_the_levels_it_walks_fills`: with exactly 300.03 it fills and the balance ends at 0.
- `dotnet test tests/Bytex.Backtest.Tests` passes (730).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## okx-connected-both-sockets

Branch: https://github.com/Sireadell/bytex/tree/sireadell-okx-connected-both-sockets

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-okx-connected-both-sockets?expand=1

### Issue

TITLE: OkxDataClient reads as connected when only its business socket has reconnected and the public socket is still down

## What happens

`OkxDataClient` opens two sockets: `/ws/v5/public` (tickers, trades, books, mark, index, funding) and `/ws/v5/business` (candles). A drop on either calls `NotifyDisconnected`. On a reconnect, each socket's `OnConnected` replays its own topics and then calls `NotifyConnected()` unconditionally.

So when both sockets drop (one network blip usually takes both) and only the business socket gets back, the client sets `IsConnected = true` and sends `OnConnected` while every quote, trade and book stream is still dead. If the public socket keeps failing, the flag stays wrong until it returns.

`BinanceDataClient` has the same two-route shape on USD-M futures and only reports connected when both routes are up (`BinanceDataClient.cs:83`, "On futures both routes have to be up"). `ReconnectTests` states the rule for every client that reconnects on its own.

## Where

`src/Bytex.Adapters.Okx/OkxDataClient.cs:146` (main a0e400c), inside `Socket(...)`'s `OnConnected`.

## Expected vs actual

Steps: connect, subscribe to a candle series, refuse new upgrades on `/ws/v5/public`, drop the public socket, drop the business socket, let the business socket reconnect, and handle one candle on it (which shows its `OnConnected` has finished).

- Expected: `IsConnected == false`, because the public socket is still down. It becomes `true` again only when the public socket reconnects.
- Actual: `IsConnected == true`.

## Test

`tests/Bytex.Adapters.Tests/Okx/OkxDataClientTests.cs`: `The_client_is_not_marked_connected_while_one_of_its_two_sockets_is_still_down`. It adds a per-path `AcceptWebSocketsOn` switch to the test `LoopbackServer`.

```text
[xUnit.net 00:00:02.20]     Bytex.Adapters.Tests.Okx.OkxDataClientTests.The_client_is_not_marked_connected_while_one_of_its_two_sockets_is_still_down [FAIL]
  Failed Bytex.Adapters.Tests.Okx.OkxDataClientTests.The_client_is_not_marked_connected_while_one_of_its_two_sockets_is_still_down [1 s]
  Error Message:
   the public socket is still down, so the client is not connected
```

### PR

## What and why

`OkxDataClient` called `NotifyConnected()` whenever either of its two sockets reconnected. After both dropped and only the business (candle) socket came back, the client read as connected while the public socket, which carries quotes, trades and books, was still down. With this change a reconnect reports connected only when both `_public` and `_business` are open, which is the rule `BinanceDataClient` already follows for its two futures routes.

Closes #ISSUE

## Tests

`OkxDataClientTests.The_client_is_not_marked_connected_while_one_of_its_two_sockets_is_still_down` fails without the fix (`IsConnected` is true while the public socket is refused). The same test checks that the client reads as connected again once the public socket returns. The test `LoopbackServer` gets an `AcceptWebSocketsOn` path filter so one path can be refused while the other reconnects.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## stop-amend-through-market

Branch: https://github.com/Sireadell/bytex/tree/sireadell-stop-amend-through-market

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-stop-amend-through-market?expand=1

### Issue

TITLE: Simulator fires a stop at once when it is amended to a trigger already through the market, though it refuses the same stop on submission

With `RejectStopOrdersAtMarket = true` (the default, docs/concepts/backtesting.md: "reject stops whose trigger is already through the market") the simulated venue refuses a new `StopMarket`/`StopLimit` whose trigger is already reached (`OrderMatchingEngine.SubmitOrder`, src/Bytex.Backtest/OrderMatchingEngine.cs:533). `ModifyOrder` (same file, lines 640-669) has no such check: it applies the new trigger and calls `MatchOrder(order, aggressive: true)`, so the stop triggers and fills at the market on the spot. An amend is a way round the refusal, and a strategy that tightens a stop past the market gets an immediate exit instead of a refusal. The post-only rule already works this way on both paths (`Post_only_order_cannot_be_modified_into_a_crossing_price`).

Reproduction: quote 100.00 / 100.10, sell stop at 99.00 accepted, then amend its trigger to 100.50. A sell stop triggers when the bid falls to the trigger; the bid 100.00 is already at or below 100.50, so this is a stop through the market.

- Expected: `OrderModifyRejected` ("already through the market"), trigger stays 99.00, status `Accepted`, no fill - the same answer a new stop at 100.50 gets.
- Actual: `Updated, Triggered, Filled` at 100.00.

Test: `ModifyAndCancelTests.Stop_order_cannot_be_modified_to_a_trigger_already_through_the_market` (tests/Bytex.Backtest.Tests/ModifyAndCancelTests.cs).

```text
  Error Message:
   events were Initialized,Submitted,Accepted,Updated,Triggered,Filled
```

### PR

## What and why

With `RejectStopOrdersAtMarket` on (the default), `OrderMatchingEngine.SubmitOrder` refuses a stop whose trigger is already through the market, but `ModifyOrder` accepted the same trigger on a working stop and then fired it at once through `MatchOrder(aggressive: true)`, filling at the market. An amend was a way round the refusal.

`ModifyOrder` now refuses an amend that moves an untriggered `StopMarket` or `StopLimit` through the market, with the same reason text as the submission check. Venues configured with `RejectStopOrdersAtMarket = false` keep triggering at once, as they do on submission. Triggered stop-limits and touch orders are unchanged.

Closes #ISSUE

## Tests

- New `ModifyAndCancelTests.Stop_order_cannot_be_modified_to_a_trigger_already_through_the_market` (tests/Bytex.Backtest.Tests/ModifyAndCancelTests.cs). Without the fix the order goes `Updated, Triggered, Filled` at 100.00.
- `dotnet test tests/Bytex.Backtest.Tests` passes (729).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## kraken-futures-trade-snapshot

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-futures-trade-snapshot

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-kraken-futures-trade-snapshot?expand=1

### Issue

TITLE: KrakenFuturesDataClient publishes the venue's trade snapshot again after every reconnect, so trades are delivered twice

## What happens

Kraken Futures answers every `trade` subscription with a `trade_snapshot` of its recent trades (`docs/integrations/kraken.md:341-342`; recorded as `KrakenPayloads.FuturesTradeSnapshot`). `KrakenFuturesDataClient` publishes the snapshot's trades as `TradeTick`s (`src/Bytex.Adapters.Kraken/KrakenFuturesDataClient.cs:338-349` at `a0e400c`, through `HandleTrade` at `:423`).

After the socket drops, `OnConnected` subscribes every feed again (`:123-140`), and the venue sends a fresh `trade_snapshot`. Nothing remembers which trades were already published, so every trade in it that was published before the drop is published again with the same `uid`. A bar aggregator or anything summing volume counts those trades twice. The same defect was reported for Hyperliquid in #1924; this is the Kraken Futures client.

## Expected vs actual

PF_XBTUSD trades subscribed; the recorded snapshot (uids cd411c24..., 26ec9b3a..., 1893f0aa...) is published oldest first. The socket drops and reconnects; the venue sends the same snapshot, then a new trade (uid 8a2be12f-7a3f-4f8f-a111-d1b5200ab1d0).

- Expected: each venue trade is delivered once, so the next trade after the reconnect is 8a2be12f-....
- Actual: the snapshot is delivered again; the next trade is cd411c24-... a second time.

## Test

`KrakenDataClientTests.Trades_a_futures_snapshot_repeats_after_a_reconnect_are_not_published_twice` in `tests/Bytex.Adapters.Tests/Kraken/KrakenDataClientTests.cs`:

```text
  Failed Bytex.Adapters.Tests.Kraken.KrakenDataClientTests.Trades_a_futures_snapshot_repeats_after_a_reconnect_are_not_published_twice [1 s]
  Error Message:
   Assert.Equal() Failure: Strings differ
           ↓ (pos 0)
Expected: "8a2be12f-7a3f-4f8f-a111-d1b5200ab1d0"
Actual:   "cd411c24-ea62-4e9d-ab93-d58ce635654a"
           ↑ (pos 0)
```

## Fix

Remember per contract the time of the newest trade published and the uids at that time, and skip snapshot trades at or before it. The first snapshot, newer snapshot trades (made while the socket was down) and live trades are published as before.

### PR

## What and why

Kraken Futures answers every `trade` subscription with a `trade_snapshot` of recent trades, and `KrakenFuturesDataClient` subscribes again after a reconnect, so the trades it had already published before the drop were published a second time. The client now remembers, per contract, the time of the newest trade it published and the uids at that time; a snapshot trade older than that, or at that time with a uid already seen, is skipped. The first snapshot, snapshot trades made while the socket was down, and live trades are published as before.

Closes #ISSUE

## Tests

`KrakenDataClientTests.Trades_a_futures_snapshot_repeats_after_a_reconnect_are_not_published_twice` publishes the recorded snapshot, drops the socket, replays the same snapshot and a new trade on the new session. Without the fix the next tick is the repeated uid `cd411c24-...` instead of the new `8a2be12f-...`. Full `Bytex.Adapters.Tests` passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## candle-series-combined-names

Branch: https://github.com/Sireadell/bytex/tree/sireadell-candle-series-combined-names

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-candle-series-combined-names?expand=1

### Issue

TITLE: CandleSeries.Parse reads "minute,hour" as a day series and "bid,ask" as a mid series

## What happens

`CandleSeries.Parse` / `TryParse` and `SamplingRule.Parse` read the aggregation, price basis and origin with `Enum.Parse(..., ignoreCase: true)`:

- `src/Bytex.Core/Model/Data/MarketData.cs:108` (price basis)
- `src/Bytex.Core/Model/Data/MarketData.cs:123` (`ParseAggregation`)
- `src/Bytex.Core/Model/Data/MarketData.cs:151` (origin)

`Enum.Parse` also accepts a number and a comma-separated list of names, and ORs the listed values together. These enums are not flags, so the OR lands on another member. The `Enum.IsDefined` check that follows does not catch it:

- `minute,hour` = 9 | 10 = 11 = `Day`
- `tick,volume` = 1 | 3 = 3 = `Volume`
- `bid,ask` = 1 | 2 = 3 = `Mid`
- `9` = `Minute`, `4` = `Last`, `1` = `Provider`

A series id that names two settings, or names a number instead of a setting, parses without error as a different series. Its `ToString()` is then a different identity from the input. This affects ids passed to `--candle-series` in the CLI, read by the JSON converters, and read by `BacktestBatch`. The existing `Invalid_or_unknown_series_are_rejected` test shows that unknown settings are meant to be refused.

Expected: `TryParse` returns false for each of these strings.
Actual: it returns true with the series shown below.

Test: `VersionedIdentityTests.Series_settings_must_each_name_one_value` in `tests/Bytex.Core.Tests/Model/VersionedIdentityTests.cs`.

```text
'bx-candle:v2/OKX/BTC-USDT/minute/1/bid,ask/provider' parsed as bx-candle:v2/OKX/BTC-USDT/minute/1/mid/provider
'bx-candle:v2/OKX/BTC-USDT/9/1/last/provider' parsed as bx-candle:v2/OKX/BTC-USDT/minute/1/last/provider
'bx-candle:v2/OKX/BTC-USDT/minute/1/last/1' parsed as bx-candle:v2/OKX/BTC-USDT/minute/1/last/provider
'bx-candle:v2/OKX/BTC-USDT/minute/1/4/provider' parsed as bx-candle:v2/OKX/BTC-USDT/minute/1/last/provider
'bx-candle:v2/OKX/BTC-USDT/tick,volume/100/last/provider' parsed as bx-candle:v2/OKX/BTC-USDT/volume/100/last/provider
'bx-candle:v2/OKX/BTC-USDT/minute,hour/1/last/provider' parsed as bx-candle:v2/OKX/BTC-USDT/day/1/last/provider
Failed!  - Failed:     6, Passed:     0, Skipped:     0, Total:     6
```

#1816 reported the same `Enum.Parse` behaviour in `DocumentValidator`. This report is about the core identity parser, which the fix for #1816 (#1817) does not change.

### PR

## What and why

`CandleSeries.Parse` and `SamplingRule.Parse` read each setting with `Enum.Parse`. That method also accepts a number or a comma list and ORs the values, so `minute,hour` parsed as a day series, `bid,ask` as a mid series and `9` as minute. A new internal `SamplingRule.ParseName<TEnum>` accepts only one name made of letters. Matching is still case-insensitive, and the aggregation still accepts underscores. Anything else throws `FormatException`, which `TryParse` already maps to false. The aggregation, the price basis and the origin all go through it.

Closes #ISSUE

## Tests

`VersionedIdentityTests.Series_settings_must_each_name_one_value` covers combined names for the aggregation and the price basis, and numbers for all three settings. It fails on main and passes with the fix. The rest of `Bytex.Core.Tests` (1750 tests) passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

