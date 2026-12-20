# 6 more ByteX bugs ready to post (round 17, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 20.

Posting order: status-limits-drawdown, merge-history-repeat, provider-gap-window, terminal-close-latency, gate-spot-empty-side-quote, quote-quantity-estimate. gate-spot-empty-side-quote is the spot twin of #1852 (futures, fixed in 1.0.1). quote-quantity-estimate has limited impact (only quote-sized orders from user code).

---

## status-limits-drawdown

Branch: https://github.com/Sireadell/bytex/tree/sireadell-status-limits-drawdown

### Issue

TITLE: The control channel's limits leave out maxDrawdown, lossReset and maxPositionBase, so a host that sends them back clears them

Engine 1.0.1 added `MaxDrawdown`, `DrawdownBaseline`, `LossReset` and `MaxPositionBase` to `RiskLimits`, and `OrderPolicy` enforces them. `NodeControlServer.LimitsPayload` (src/Bytex.Live/Control/NodeControl.cs:491-508 on 1aa9c57) was not updated, so the `limits` in every `status`, `heartbeat` and `view` still carries only the 1.0.0 fields.

The protocol note (docs/design/0009-node-control-protocol.md, "The switch and the limits") says these limits are "written as the text a host would send back", and the comment on `LimitsPayload` says "what a monitor shows and what it may send are the same thing". The `limits` command replaces the whole `RiskLimits`. A host that reads the limits, changes one value and sends them back turns off the node's drawdown stop and its per-instrument position caps, and resets the loss window to 00:00 UTC. A monitor also cannot show that a drawdown limit is set.

Expected: a node configured with `maxDrawdown: "10%"`, `drawdownBaseline: sinceStart`, `lossReset: 08:00:00` and `maxPositionBase: {"BTCUSDT.FAKE": 2}` reports all four, and reading the reported object back with `BytexJson.Strict` gives the same limits.
Actual: none of the four is in the payload. Reading it back gives `MaxDrawdown = null`, `LossReset = 0`, `DrawdownBaseline = Day` and `MaxPositionBase = null`.

Test: `NodeControlTests.The_reported_limits_carry_every_limit_the_node_enforces` (tests/Bytex.Live.Tests/NodeControlTests.cs)

```text
  Failed Bytex.Live.Tests.NodeControlTests.The_reported_limits_carry_every_limit_the_node_enforces [83 ms]
   Assert.Equal() Failure: Strings differ
Expected: "10%"
Actual:   null
```

### PR

## What and why

The `limits` that the control channel reports in `status`, `heartbeat` and `view` now include `maxDrawdown`, `drawdownBaseline`, `lossReset` and `maxPositionBase`. They use the same wire form the `limits` command reads: the limit as text, the baseline as a camelCase name, the reset as a `TimeSpan`, and the caps as the per-instrument map.

These four limits arrived with 1.0.1 and `OrderPolicy` enforces them, but `LimitsPayload` still listed only the older fields. The protocol says the reported limits are what a host sends back, and the `limits` command replaces the whole set. So a host that echoed them back cleared the drawdown stop and the position caps.

Closes #ISSUE

## Tests

`NodeControlTests.The_reported_limits_carry_every_limit_the_node_enforces` configures all four limits, checks that each one is reported under its wire name, and reads the reported object back with `BytexJson.Strict`. It fails without the fix (`maxDrawdown` is missing). The existing field-coverage guard passes because each new field is asserted by name.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## merge-history-repeat

Branch: https://github.com/Sireadell/bytex/tree/sireadell-merge-history-repeat

### Issue

TITLE: A history answer that repeats a cached quote or tick bar puts it in the cache twice

When a request's answer overlaps data the subscription already put in the cache, `Cache.MergeHistory` is meant to merge each stream once. Trades are matched by `(EventTime, TradeId)` and time bars by `EventTime`, but quotes are matched by the whole `QuoteTick` record and non-time bars (tick, volume, value...) by the whole `Bar` record (`src/Bytex.Core/Caching/Cache.cs:543` and `:546` on 1aa9c57). Both records include `CreatedTime`, the time this node received the item. A history answer is stamped when it arrives, so the same quote or tick bar comes back with a later `CreatedTime`, is not recognised, and is stored a second time.

Example: a live quote 99/101 at 00:03 (created 00:03) is cached; a quote-history answer at 00:04 contains that same quote (created 00:04).

- Expected: `Cache.QuoteTicks(BTCUSDT)` holds one quote at 00:03 (same observation; only the receive stamp differs). Same for a 100-tick bar.
- Actual: two quotes at 00:03, and two identical tick bars at 00:03. `QuoteTickCount`/`BarCount` are inflated and anything that walks the cached window counts the observation twice; repeated requests keep using up capacity.

Test: `MarketDataServiceTests.History_that_repeats_a_live_quote_or_tick_bar_with_a_later_created_time_is_cached_once` in `tests/Bytex.Core.Tests/Engines/MarketDataServiceTests.cs`.

```text
Assert.Equal() Failure: Collections differ
Expected: <generated>                              [2024-01-01T00:03:00.0000000Z]
Actual:   ListSelectIterator<QuoteTick, UnixNanos> [2024-01-01T00:03:00.0000000Z, 2024-01-01T00:03:00.0000000Z]
```

With only the quote half fixed, the tick bar half fails the same way:

```text
Assert.Equal() Failure: Collections differ
Expected: <generated>                        [2024-01-01T00:03:00.0000000Z]
Actual:   ListSelectIterator<Bar, UnixNanos> [2024-01-01T00:03:00.0000000Z, 2024-01-01T00:03:00.0000000Z]
```

### PR

## What and why

`Cache.MergeHistory` matched quotes and non-time bars by the whole record, `CreatedTime` included. A history answer is stamped when it arrives, so a quote or tick bar the subscription had already cached came back with a later `CreatedTime` and was stored twice. Quotes and non-time bars are now compared with `CreatedTime` cleared, the way trades (trade id) and time bars (event time) already ignore it. The cached copy is the one kept. Internal change only, no public API change.

Closes #ISSUE

## Tests

- `MarketDataServiceTests.History_that_repeats_a_live_quote_or_tick_bar_with_a_later_created_time_is_cached_once`: before the fix the cache holds the 00:03 quote twice (and the 00:03 tick bar twice); after it, once each. Each half fails on its own without its part of the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## provider-gap-window

Branch: https://github.com/Sireadell/bytex/tree/sireadell-provider-gap-window

### Issue

TITLE: TimeBarAggregator withholds a computed window from provider bars when its last finer interval had no trades

**What happens**

Since 1.0.1 a computed time window built from finer provider bars is held at its close when the last finer bar seen is the one just before the close (`src/Bytex.Core/Engines/SamplingMethod.cs:483-486` on 1aa9c57), waiting for the finer bar stamped with the close. If instead a later finer bar or the next close comes first, `DiscardExpiredWindow` (lines 458-467, called from 433 and 476) throws the window away and counts it in `Incomplete`.

Venues send no candle for an interval without trades (the Kraken clients say so in `KrakenFuturesDataClient.cs:648-650`). So a five-minute window whose fifth minute was quiet is never published, while the same window with its third minute quiet is published from the four minutes that exist. Both windows hold every trade there was.

**Expected vs actual** (5-minute computed series, 1-minute provider bars, price 10+i and volume 1 at minute i, minute 5 absent)

- Expected: bar at 5:00 O 11.00 H 14.00 L 11.00 C 14.00 V 4.000 (minutes 1-4), then bar at 10:00 O 16 H 20 L 16 C 20 V 5.000. With minute 3 absent instead, main already publishes the 5:00 bar (V 4.000).
- Actual: only the 10:00 bar. `Incomplete` is 1. With no bars at all after minute 4, the 10:00 timer also discards the window and nothing is published.

A backtest on candles from such a venue loses every computed window whose last finer interval was quiet.

**Tests** (`tests/Bytex.Core.Tests/Engines/SamplingMethodTests.cs`)
`A_window_whose_provider_skipped_a_quiet_minute_is_published(quiet: 3|5)` and `A_window_whose_last_minutes_were_quiet_is_published_by_the_next_close`:

```text
  Failed Bytex.Core.Tests.Engines.SamplingMethodTests.A_window_whose_last_minutes_were_quiet_is_published_by_the_next_close [28 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
  Failed Bytex.Core.Tests.Engines.SamplingMethodTests.A_window_whose_provider_skipped_a_quiet_minute_is_published(quiet: 5) [8 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
```

### PR

## What and why

`TimeBarAggregator` holds a window built from finer provider bars at its close until the finer bar stamped with that close arrives (the #882 fix in 1.0.1). Venues send no candle for an interval without trades. So when the window's last finer interval was quiet, the next finer bar or the next close discarded the whole window as incomplete. A window with a quiet interval anywhere else was published.

A later bar from the same source, or the next close, now shows that the final bar does not exist. The held window is published as it stands, with the same `EventTime`. Its creation time is the later of the hold and the event that closed it. Ticks that arrive during the hold still discard it as before, because a tick does not show that the finer bar is missing.

Closes #ISSUE

## Tests

- `SamplingMethodTests.A_window_whose_provider_skipped_a_quiet_minute_is_published(quiet: 5)`: without the fix only the 10:00 bar is published (`Expected: 2, Actual: 1`). With the fix the 5:00 bar is O 11 H 14 L 11 C 14 V 4. The `quiet: 3` case passes before and after the fix, as the control.
- `SamplingMethodTests.A_window_whose_last_minutes_were_quiet_is_published_by_the_next_close`: without the fix no bar is published. With the fix the 5:00 bar is published at the 10:00 close.
- Full `Bytex.Core.Tests` passes (2064). `Bytex.Backtest.Tests` `HistoricalInputsTests` passes.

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

## terminal-close-latency

Branch: https://github.com/Sireadell/bytex/tree/sireadell-terminal-close-latency

### Issue

TITLE: closePositionsAtEnd always fails on a venue with a latency: the terminal close is still in flight when the engine checks it

A backtest with `"closePositionsAtEnd": true` and a venue `latency` greater than zero fails whenever a position is open at the end, even though the venue has the price and liquidity to close it.

`BacktestEngine.EndWithPaperClose` (src/Bytex.Backtest/BacktestEngine.cs:408-431 on 1aa9c57) sets Reducing, calls `PaperShutdown.Flatten` for each strategy, and then immediately checks `Cache.PositionsOpen()` / `Cache.OrdersOpen()`. With a latency, `SimulatedExchange.Enqueue` puts the reduce-only close (and the cancels) in its in-flight queue, due at end + latency. Nothing advances the clock after that, so the close never reaches the matching engine and the run throws:

`Stop and close could not finish with the available prices and liquidity.`

docs/concepts/backtesting.md says the engine submits reduce-only market orders at the final simulated time and fails only when a position or order remains. Paper applies the same latency and then fills, so the expected result is that the close is carried out once the latency elapses (closed at end + latency), not a failed run.

Reproduction: the golden EMA run ending at 00:09:30 (position open since 00:09:00.1), venue latency 100 ms, `ClosePositionsAtEnd = true`, buffered or chunked.

Expected: run completes, one position with exitReason `shutdown`, closed at 00:09:30.1.
Actual: InvalidOperationException, no result.

Test: `BacktestNodeTests.Terminal_close_on_a_venue_with_latency_carries_out_the_close_when_its_latency_elapses` (tests/Bytex.Backtest.Tests/BacktestNodeTests.cs)

```text
  Failed Bytex.Backtest.Tests.BacktestNodeTests.Terminal_close_on_a_venue_with_latency_carries_out_the_close_when_its_latency_elapses(chunk: null)
  Error Message:
   System.InvalidOperationException : Stop and close could not finish with the available prices and liquidity.
     at Bytex.Backtest.BacktestEngine.EndWithPaperClose() in src/Bytex.Backtest/BacktestEngine.cs:line 424
  Failed Bytex.Backtest.Tests.BacktestNodeTests.Terminal_close_on_a_venue_with_latency_carries_out_the_close_when_its_latency_elapses(chunk: 5)
  Error Message:
   System.InvalidOperationException : Stop and close could not finish with the available prices and liquidity.
```

### PR

## What and why

`BacktestEngine.EndWithPaperClose` sent the reduce-only closes and cancels and then checked for open positions and orders straight away. On a venue with a latency those commands sit in the venue's in-flight queue until end + latency, and nothing advanced the clock to that time, so every `closePositionsAtEnd` run with an open position failed with "could not finish with the available prices and liquidity". After flattening, the engine now advances through the venues' due commands (as Paper does when its latency elapses) before it checks. Runs without latency are unchanged.

Closes #ISSUE

## Tests

- `BacktestNodeTests.Terminal_close_on_a_venue_with_latency_carries_out_the_close_when_its_latency_elapses` (buffered and chunked): fails without the fix with the InvalidOperationException above, passes with it; the position closes with exitReason `shutdown` at end + 100 ms.
- Full `Bytex.Backtest.Tests` (1005) and `Bytex.Live.Tests` PaperClose tests pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## gate-spot-empty-side-quote

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gate-spot-empty-side-quote

### Issue

TITLE: GateDataClient (spot) publishes a quote with a bid or ask of 0 when one side of the book is empty

## What happens

`GateDataClient.HandleBookTicker` (src/Bytex.Adapters.Gate/GateDataClient.cs:361-375 on 1aa9c57) reads `b`, `a`, `B` and `A` with `Dec` and always publishes a `QuoteTick`. An empty side arrives as an empty price string, which `Dec` reads as 0, so a one-sided spot book goes out as a quote priced at 0.

Engine 1.0.1 already handles this everywhere else in Gate: `GateFuturesDataClient.HandleBookTicker` returns when any of the four fields is 0 or less (GateFuturesDataClient.cs:454, test `Vacant_prices_do_not_create_empty_quotes`), and the spot client's own depth path (`GateStream.Snapshot`, GateStream.cs:124) skips levels at 0 and publishes no quote when a side is missing. Only the spot `book_ticker` path was left out.

## Expected vs actual

Three spot `book_ticker` pushes: no bids (`"b":"","B":"0"`), no asks (`"a":"","A":"0"`), then the recorded fixture `GatePayloads.SpotBookTicker`.

- Expected (same rule as the futures client and the spot depth path): no quote for the two one-sided pushes; the first quote is bid 83790.9 / ask 83791.
- Actual: the first quote has bid 0 and ask 83791, so its mid is 41895.5.

Test: `GateDataClientTests.A_spot_book_ticker_with_an_empty_side_is_not_a_quote` in tests/Bytex.Adapters.Tests/Gate/GateDataClientTests.cs.

```text
  Failed Bytex.Adapters.Tests.Gate.GateDataClientTests.A_spot_book_ticker_with_an_empty_side_is_not_a_quote [301 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Tuple (83790.9, 83791)
Actual:   Tuple (0, 83791.0)
```

## Impact

On a thin spot pair, a moment with no bids or no asks reaches strategies, quote-built bars and Paper as a price of 0.

### PR

## What and why

`GateDataClient.HandleBookTicker` turned an empty side of Gate spot's `book_ticker` (an empty price string, read as 0) into a quote with a bid or ask of 0. This applies the guard the derivative client already has: no quote while either side's price or size is 0 or less. That also matches how the spot depth path (`GateStream.Snapshot`) treats an empty side.

Closes #ISSUE

## Tests

`GateDataClientTests.A_spot_book_ticker_with_an_empty_side_is_not_a_quote` sends a push with no bids, one with no asks, then the recorded spot fixture, and expects the first quote to be the fixture's. It fails without the fix (first quote has bid 0).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## quote-quantity-estimate

Branch: https://github.com/Sireadell/bytex/tree/sireadell-quote-quantity-estimate

### Issue

TITLE: Order report multiplies a quote-sized order's quantity by the sizing price, so EstimatedQuoteNotional is price times too large

`OrderReportRow.From(Order, Instrument)` (src/Bytex.Backtest/Results.cs:645-648 on 1aa9c57) computes the new estimated quote value as `instrument.NotionalValue(o.InitEvent.Quantity, sizingReferencePrice)`. For a quote-sized order (`quoteQuantity: true`) the submitted quantity is already an amount of the quote currency, so the estimate is multiplied by the price a second time. The executed value in the same row is right, because fills carry base quantities.

docs/concepts/documents.md describes the column as the "estimated quote notional for the submitted quantity". For a quote-sized order that is the quantity itself.

Example: spot BTCUSDT, market buy of 1000 USDT (`quoteQuantity: true`) with a sizing reference of 100, filled at 100.

- FilledQuantity: 10 BTC, ExecutedQuoteNotional: 1000 USDT (correct)
- EstimatedQuoteNotional expected: 1000 USDT (the budget the order was sized to spend)
- EstimatedQuoteNotional actual: 100000 USDT (1000 x 100)

The wrong figure goes to orders.csv, result.json and the tearsheet's "Signal estimates and execution" table, which presents it next to the executed value as a gap between signal and execution.

Test: `BarExecutionTests.Quote_sized_order_reports_its_quote_budget_as_the_estimate` (tests/Bytex.Backtest.Tests/BarExecutionTests.cs)

```text
  Failed Bytex.Backtest.Tests.BarExecutionTests.Quote_sized_order_reports_its_quote_budget_as_the_estimate
   Assert.Equal() Failure: Values differ
Expected: 1000.00000000 USDT
Actual:   100000.00000000 USDT
```

### PR

## What and why

`OrderReportRow.From(Order, Instrument)` multiplied the submitted quantity by the sizing reference price for every order. A quote-sized order's quantity is already a quote amount, so its `EstimatedQuoteNotional` came out price times too large (a 1000 USDT buy sized at 100 reported 100000 USDT). For a quote-sized order with a sizing reference the estimate is now its own quantity in the quote currency. Base-sized orders and orders without a sizing reference are unchanged.

Closes #ISSUE

## Tests

- `BarExecutionTests.Quote_sized_order_reports_its_quote_budget_as_the_estimate`: fails without the fix (expected 1000 USDT, actual 100000 USDT), passes with it.
- Full `Bytex.Backtest.Tests` (1004) and `Bytex.Documents.Tests` SizingCeiling tests pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

