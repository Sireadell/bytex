# 3 more ByteX bugs ready to post (round D27c, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: cap-instrument-per-strategy, paper-connect-on-loop, example-range-wired-bars. cap-instrument-per-strategy and tier-account-position (NEXT-D27-BUGS.md) both edit OrderPolicy.cs in different methods. paper-connect-on-loop is the connect-path sibling of #3474; name it as related.

---

## cap-instrument-per-strategy

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cap-instrument-per-strategy

PR title: fix(core): count an instrument once against MaxOpenPositions

### Issue

TITLE: OrderPolicy MaxOpenPositions counts each strategy's position on the same instrument, so two strategies on BTC deny an order on a new instrument

`OrderPolicy.CheckCaps` (src/Bytex.Core/Engines/OrderPolicy.cs:939 on main) measures the account-wide cap as

```csharp
int positions = _cache.PositionsOpenCount() + (pending?.NewMarkets.Count ?? 0);
```

The cap is an instrument count: the code just above only lets an order through when the account is flat on its instrument (`here == 0`), the order-list path adds `NewMarkets` (instruments), and docs/concepts/risk.md says "only an instrument the account is flat on can take `MaxOpenPositions` past its cap". But `PositionsOpenCount()` counts cache positions, and a netting node keeps one position per strategy. Two strategies holding BTC on one account count as two.

Example: `MaxOpenPositions = 2`, strategy S-001 and S-002 each hold 0.01 BTC on BINANCE (the account holds one instrument). A buy of 1 ETH would make two instruments, at the cap, so it should go. Actual: denied with `POSITION_CAP: 2 open across the account reaches the cap of 2`. With a single strategy holding the same 0.02 BTC, the same ETH order goes through.

Test: `OrderPolicyCapsTests.The_account_cap_counts_an_instrument_once_when_two_strategies_hold_it`

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyCapsTests.The_account_cap_counts_an_instrument_once_when_two_strategies_hold_it [116 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: ["POSITION_CAP: 2 open across the account reaches th"···]
  Stack Trace:
     at Bytex.Core.Tests.Engines.OrderPolicyCapsTests.The_account_cap_counts_an_instrument_once_when_two_strategies_hold_it() in tests/Bytex.Core.Tests/Engines/OrderPolicyCapsTests.cs:line 84
```

Fix: count the distinct instruments of the open positions. Related but different: #640 (order lists walking past the cap across markets, fixed by `NewMarkets`), #3235 / #3070 (document risk nodes reading other strategies' exposure/loss).

### PR

## What and why

`MaxOpenPositions` is checked as a count of instruments (only an instrument the account is flat on can take it past the cap), but the held side of the count was `PositionsOpenCount()`, one per strategy position. Two strategies on the same instrument filled two slots, so an order on a new instrument was denied below the cap. The count now takes the distinct instruments of the open positions.

Closes #ISSUE

## Tests

`OrderPolicyCapsTests.The_account_cap_counts_an_instrument_once_when_two_strategies_hold_it` fails without the fix (`POSITION_CAP: 2 open across the account reaches the cap of 2`) and passes with it. Bytex.Core.Tests: 2062 passed, 0 failed.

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

## paper-connect-on-loop

Branch: https://github.com/Sireadell/bytex/tree/sireadell-paper-connect-on-loop

PR title: fix(live): connect execution clients on the runtime thread

### Issue

TITLE: TradingNode connects execution clients off the runtime thread, so a paper venue subscribes the book and seeds its matching engine beside the loop

`TradingNode.StartAsync` (src/Bytex.Live/TradingNode.cs:564 on main) runs `await client.ConnectAsync(...)` right after `await _loop.InvokeAsync(() => StartComponent(client)).ConfigureAwait(false)`. That continuation runs on a thread-pool thread (the loop's completion source runs continuations asynchronously), so every execution client connects off the runtime thread. By then the data clients are connected and the loop is already delivering their messages.

`SandboxExecutionClient.ConnectAsync` is entirely synchronous and touches runtime state: it subscribes bus handlers, sends `SubscribeOrderBookDeltas` through `MessageBus.Send` (SandboxExecutionClient.cs:539, so `MarketDataService.HandleSubscribe` and its subscription maps run on the pool thread), and feeds the cached book or quote into its matching engine (lines 460-467) while the loop can already call `OnMarketData` on the same engine. The loop's own contract is that everything from I/O or timers is posted to it.

Expected: the book subscription reaches the data client on `node.Loop`'s thread. Actual: it arrives on a pool thread.

Test: `TradingNodeTests.A_paper_venue_connects_on_the_runtime_thread` (sandbox node, MatchAgainstBook = true; the fake data client records the thread of each SubscribeAsync).

```text
  Failed Bytex.Live.Tests.TradingNodeTests.A_paper_venue_connects_on_the_runtime_thread [181 ms]
  Error Message:
   the paper venue asked for the book from a thread-pool thread, not from the runtime thread
  Stack Trace:
     at Bytex.Live.Tests.TradingNodeTests.A_paper_venue_connects_on_the_runtime_thread() in tests/Bytex.Live.Tests/TradingNodeTests.cs:line 1076
```

Related but different: #3474 (QueryOrder answer applied off the runtime thread, a client base continuation), #3190 (paper venue leaves its book subscription after disconnect), #543 (paper restore atomicity on a retried connect).

### PR

## What and why

`TradingNode.StartAsync` now starts each execution client's `ConnectAsync` on the runtime loop (`await _loop.InvokeAsync(() => client.ConnectAsync(ct))`, then awaits the returned task). The paper venue's connect is synchronous and subscribes to the bus, asks the market data service for the book and seeds its matching engine, so all of it now runs on the runtime thread instead of beside the loop. A real adapter's I/O continuations still complete wherever they complete, as before.

Closes #ISSUE

## Tests

`TradingNodeTests.A_paper_venue_connects_on_the_runtime_thread` fails without the fix (the book subscription reaches the data client from a pool thread) and passes with it. The fake data client records the thread of each subscription.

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

## example-range-wired-bars

Branch: https://github.com/Sireadell/bytex/tree/sireadell-example-range-wired-bars

PR title: fix(examples): measure the bar wired to example.range, not the primary bar

### Issue

TITLE: example.range ignores its wired bars input and measures the primary bar, so a document that feeds it a slower series trades on the wrong bars

`example.range`, the shipped example node in `examples/Bytex.Examples.Nodes`, declares a required `bars` input (`ValueKind.Bars`). But `BarRangeNode.Evaluate` (examples/Bytex.Examples.Nodes/ExampleNodes.cs:123-124 on main) computes `(High - Low) / Close` from `ctx.Bar`, which is the frame's primary bar. It never reads the input. Built-in bar nodes such as `cond.pinBar` read `ctx.Bars("bars")` (src/Bytex.Documents/Catalog/Types/ConditionNodes.cs:391).

So when a document wires `range:bars` to a `data.bars` node over a second series, for example five-minute bars beside the primary minute bars, the node publishes the minute bar's range, and `wide` drives entries off bars the author never wired.

Repro: `first-wide-bar.json` with a second series `slow` (step 5), and `range:bars` wired from `data.bars` over `slow`. Primary minute bars are flat (H = L = C = 100). Every five-minute bar has H 110, L 90, C 100.
- Expected: range = (110 - 90) / 100 = 0.2, `wide` is true, and the first wide bar of the day sends one buy.
- Actual: range = 0 (the flat minute bar), `wide` never turns true, and no order goes out.

Test: `ExamplePluginNodeTests.The_range_node_measures_the_bars_wired_to_it_not_the_primary_bar` (tests/Bytex.Documents.Tests).

```text
[xUnit.net 00:00:01.26]     Bytex.Documents.Tests.ExamplePluginNodeTests.The_range_node_measures_the_bars_wired_to_it_not_the_primary_bar [FAIL]
  Failed Bytex.Documents.Tests.ExamplePluginNodeTests.The_range_node_measures_the_bars_wired_to_it_not_the_primary_bar [23 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 0.2
Actual:   0
  Stack Trace:
     at Bytex.Documents.Tests.ExamplePluginNodeTests.The_range_node_measures_the_bars_wired_to_it_not_the_primary_bar() in tests/Bytex.Documents.Tests/ExamplePluginNodeTests.cs:line 171
```

This is a different bug from #1617, which is about the node's default threshold.

### PR

## What and why

`example.range` declares a required `bars` input but measured `ctx.Bar`, the frame's primary bar. When it was wired to a slower series, it reported the primary bar's range, so entries were driven by the wrong bars. It now reads the bar on its input with `ctx.Bars("bars")`, as `cond.pinBar` does. When the input has no value yet, `wide` is false. This is the example that node authors copy.

Closes #ISSUE

## Tests

`ExamplePluginNodeTests.The_range_node_measures_the_bars_wired_to_it_not_the_primary_bar` runs the shipped `first-wide-bar` document with `range` wired to a five-minute series over flat minute bars. It fails on main (range 0 instead of 0.2, no buy) and passes with the fix. Bytex.Documents.Tests: 636 of 636 pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

