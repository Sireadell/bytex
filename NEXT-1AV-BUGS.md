# 2 more ByteX bugs ready to post (round 73, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27). No exchange keys needed.

- paper-candle-replays-ticks: MEDIUM. On a paper venue fed quotes/trades, each candle is walked again afterwards, so a limit placed late in the minute fills at a dip from before it existed. Near #839 (bar vs bar, fixed in 1.0.1); this is ticks then bar.
- faulted-module-result: LOW-MEDIUM. A backtest stopped by a faulted runtime module or exec algorithm reports no fault: no STOPPED line, the tearsheet says the run finished as written, batch counts it a success, CLI exits 0. Follow-up to #1053/#1054.

---

## paper-candle-replays-ticks

Branch: https://github.com/Sireadell/bytex/tree/sireadell-paper-candle-replays-ticks

### Issue

TITLE: Paper venue walks a candle after matching that minute's quotes and trades, so a limit placed late in the minute fills at an earlier dip

## What happens

`SandboxExecutionClient` passes every bar of its venue to `SimulatedExchange.ProcessBar` (`src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:261` subscribes, `:607` calls it), even for a market whose quotes, trades or book it already matches tick by tick. The matching engine then walks the candle's open, low, high and close again (`src/Bytex.Backtest/OrderMatchingEngine.cs:314-345`). These are prices from earlier in the minute. A limit order placed after the market left them still gets filled at them.

The recovery path already avoids this: `ApplyRecoveryBar` (`SandboxExecutionClientShutdown.cs:33-37`) does not use a candle when a quote or book exists. The normal path does not check.

## Example (one-minute venue candle, quotes and trades streaming)

- 5 s: quote 97.90/98.00, trade at 98.00
- 10 s: quote 100.00/100.10, trade at 100.05
- 50 s: buy limit 1 @ 99.00 is placed and rests (ask 100.10)
- 60 s: the venue's candle for that minute arrives: O 100.00, H 100.10, L 98.00, C 100.05

Expected: the order is still working. No quote or trade after 50 s was at or below 99. The 98 in the candle is the 5 s trade the venue already saw.
Actual: the candle walk sets the price to 98.00, and the order fills as a maker at 99.00.

## Test

`A_venue_candle_does_not_fill_a_limit_on_a_dip_the_venue_already_traded_before_the_order` in `tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs`, on 1aa9c57:

```text
  Failed Bytex.Live.Tests.Sandbox.SandboxExecutionClientTests.A_venue_candle_does_not_fill_a_limit_on_a_dip_the_venue_already_traded_before_the_order [268 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [OrderFilled { ... ClientOrderId = O-20231114-221410-001-001-1, VenueOrderId = V-1, ... OrderSide = Buy, OrderType = Limit, LastQty = 0.30000, LastPx = 99.00, ... LiquiditySide = Maker, ... }]
```

## Related, not the same

- #839: a coarser bar replays a finer bar series. 1.0.1 added `_finestBar` for that case, but a bar coming after tick data is not covered.
- #2879: a candle refills book liquidity that was already used up.

### PR

## What and why

Closes #ISSUE

On a market where the paper venue already matches quotes, trades or depth, `SandboxExecutionClient` now skips candles. It still uses them on a market that has nothing finer. Before this change, every candle was walked again after its ticks. A resting limit placed late in the interval could fill at a low from before the order existed.

The venue keeps a set of markets it has matched on ticks. Quotes, trades and book updates add to it. `RequireFreshMarket` clears it, just like the other fresh-market state. The recovery-close path already avoids candles when a quote or book exists (`ApplyRecoveryBar`). This change brings the normal path in line with it.

## Tests

- `A_venue_candle_does_not_fill_a_limit_on_a_dip_the_venue_already_traded_before_the_order` (`tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs`) fails on main with a fill at 99.00 and passes with the fix.
- Existing sandbox candle tests still pass: bars-only markets, computed bars after a pause, market orders on a published candle.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## faulted-module-result

Branch: https://github.com/Sireadell/bytex/tree/sireadell-faulted-module-result

### Issue

TITLE: A backtest stopped by a faulted runtime module or execution algorithm reports no fault in its result

With `StopOnRuntimeModuleFault = true`, `BacktestEngine` ends the run when any runtime module, execution algorithm (order schedule) or strategy faults (`src/Bytex.Backtest/BacktestEngine.cs:402-404`). The result only looks at strategies:

```csharp
FaultedStrategies = engine.TradingRuntime.ModuleHost.Strategies.Where(s => s.IsFaulted)...  // Results.cs:349
```

So when a plain runtime module or a TWAP schedule faults, the run is cut short at the fault, but:

- `FaultedStrategies` is empty, so `Summary()` prints no `STOPPED:` line (`Results.cs:597-601`);
- the tearsheet says "No strategy faulted: the run finished as written." (`Tearsheet.cs:120-122`);
- `BacktestNode.RunBatchAsync` counts the run as a success (`BacktestNode.cs:449-452`), and `bytex backtest` exits 0.

The numbers only cover the time up to the fault, and nothing in the result says so.

Expected: the result names the faulted component (`Failing-001`), as it does for a strategy, so the run shows as stopped. `docs/extending.md` says a faulted component is why "a run's result names the strategies that faulted".

Test: `BacktestEngineTests.A_run_stopped_by_a_faulted_runtime_module_names_it_in_the_result` in `tests/Bytex.Backtest.Tests/BacktestEngineTests.cs`. It uses the test file's existing `FailingModule`, which throws on its first quote at 1000 ms. `BacktestEnd` is 1000 ms (the run did stop), but:

```text
Assert.Equal() Failure: Collections differ
                     ↓ (pos 0)
Expected: <generated>  ["Failing-001"]
Actual:   List<string> []
```

Related but different: #1053 (the engine did not stop on a non-strategy fault; it does now, but the result was not updated), #626 (CLI exit code for faulted batch/search strategies).

### PR

## What and why

Closes #ISSUE

`StopOnRuntimeModuleFault` ends a run when any runtime module, execution algorithm or strategy faults, but `BacktestResult.FaultedStrategies` was built from strategies only. A run stopped by a faulted runtime module or TWAP schedule therefore had an empty fault list, no `STOPPED:` line in the summary, a tearsheet saying the run finished as written, and counted as a success in a batch.

The result now lists every faulted component in the module host (runtime modules, execution algorithms and strategies) by id. A strategy's id is unchanged, so runs where only strategies fault report exactly as before. The XML doc on `FaultedStrategies` says so; there is no signature change.

## Tests

`BacktestEngineTests.A_run_stopped_by_a_faulted_runtime_module_names_it_in_the_result` fails without the fix (`Expected ["Failing-001"], Actual []`) and passes with it. `Bytex.Backtest.Tests` (1004), `Bytex.Documents.Tests` (635) and `Bytex.Cli.Tests` (350) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
