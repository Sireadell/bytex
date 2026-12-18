# 3 more ByteX bugs ready to post (drafts)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main a0e400c. Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream.

---

## past-alert-clock

Branch: https://github.com/Sireadell/bytex/tree/sireadell-past-alert-clock

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-past-alert-clock?expand=1

### Issue

TITLE: BacktestEngine winds the clock back to run an alert set for a time the run has already passed

`IClock.SetTimeAlert` takes `allowPast = true` by default (`src/Bytex.Core/Timing/Clocks.cs:27,172`), and `SetTimer` takes any `start`, so a strategy can schedule a time the run has already left - an alert computed from a bar or quote that arrived late, or a daily timer started from midnight after midnight. `TestClock.AdvanceTime` returns such an event on the next advance, and `BacktestEngine.Advance` (`src/Bytex.Backtest/BacktestEngine.cs:375-381`) then calls `_clock.SetTime(handler.Event.EventTime)`, setting simulated time back to the scheduled moment before it runs the handler.

Everything the handler does is then stamped before data the run has already dispatched. An order sent from it is submitted, accepted and filled at the old time, against the price of the later data.

Example: quotes at 1000 ms (100.00/100.10) and 3000 ms (200.00/200.10). While handling the 3000 quote the strategy sets an alert for 2000 ms that sends a market buy.

Expected: the alert fires at the time the run has reached, 3000 ms (it cannot happen earlier than the 3000 quote that was already seen, the way `LiveClock` fires a past alert straight away); the buy fills at 200.10 at 3000 ms.
Actual: the handler runs with the clock at 2000 ms; the order is created, accepted and filled at 2000 ms at 200.10 - a price from a quote at 3000.

Test: `BacktestEngineTests.Alert_set_for_a_time_the_run_has_already_passed_fires_now_without_winding_the_clock_back` in tests/Bytex.Backtest.Tests/BacktestEngineTests.cs.

```text
  Failed Bytex.Backtest.Tests.BacktestEngineTests.Alert_set_for_a_time_the_run_has_already_passed_fires_now_without_winding_the_clock_back [307 ms]
   Assert.Equal() Failure: Collections differ
Expected: <generated>                   ["1000|quote BTCUSDT 100.00/100.10", "3000|quote BTCUSDT 200.00/200.10", "3000|late alert"]
Actual:   IListSkipTakeIterator<string> ["1000|quote BTCUSDT 100.00/100.10", "3000|quote BTCUSDT 200.00/200.10", "2000|late alert"]
```

Related but different: #897 / PR #898 cover a timer set during an advance that fires late. A time that has already passed still winds the clock back with that change. Both edit `BacktestEngine.Advance`, so whichever merges second may need a small rebase.

### PR

## What and why

`TestClock` accepts an alert (or a timer start) in the past, and `BacktestEngine.Advance` set the clock back to the event's own time before running its handler. Anything the handler did - an order, a note, a new timer - was stamped before data the run had already dispatched, and an order was filled at the old time against the newer price.

`Advance` now remembers the time the run had reached before advancing, and runs a handler due before it at that time instead (commands in flight are still run up to the same time first). Timers due between that time and the next element are unchanged: they still run at their own time.

Closes #ISSUE

## Tests

- New `BacktestEngineTests.Alert_set_for_a_time_the_run_has_already_passed_fires_now_without_winding_the_clock_back` (tests/Bytex.Backtest.Tests/BacktestEngineTests.cs). Without the fix the alert and its order run at 2000 ms, after the 3000 ms quote.
- The existing timer ordering tests (`Timers_fire_in_simulated_time_between_data_events_and_before_data_with_the_same_timestamp`, `Alert_due_at_the_timestamp_of_a_data_element_runs_before_that_element_is_processed`) still pass.
- `dotnet test tests/Bytex.Backtest.Tests` (729) and `dotnet test tests/Bytex.Documents.Tests` (433) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## venue-created-time

Branch: https://github.com/Sireadell/bytex/tree/sireadell-venue-created-time

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-venue-created-time?expand=1

### Issue

TITLE: Simulated venue fills an order at the data's source time, so a fill can come before the order was accepted

The backtest engine orders data and moves its clock by `CreatedTime` (docs/concepts/data.md: "The engine orders data by `CreatedTime`"), and order book data is matched at the clock time. Quotes, trades and bars, though, are matched at their `EventTime`:

- `src/Bytex.Backtest/OrderMatchingEngine.cs:154,168,227` set `_now = quote/trade/bar.EventTime`
- `src/Bytex.Backtest/SimulatedExchange.cs:368,374,379,385,390,396` pass `EventTime` to `ProcessDueCommands` and `CheckMargin`

Recorded data has both times and they differ: Tardis quotes carry the exchange timestamp as `EventTime` and the local receive timestamp as `CreatedTime`. A quote that reaches the run after an order was accepted then fills that order at a time before it was accepted, and the position opens before the order existed.

Example: quote at 1000 ms; a strategy places a buy limit at 99.00 at 1200 ms (accepted at 1200); the next quote happened at 1100 ms (ask 98.90) and was received at 1500 ms, so the run delivers it at 1500.

Expected: the order fills when the run matches it, at 1500 ms (accepted 1200 <= filled 1500), and the position opens at 1500.
Actual: `OrderFilled.EventTime` and `Position.TsOpened` are 1100 ms, before `OrderAccepted` (1200) and before the order was created.

Test: `BacktestEngineTests.Venue_stamps_a_fill_with_the_time_the_run_delivered_the_quote_not_the_quotes_source_time` in tests/Bytex.Backtest.Tests/BacktestEngineTests.cs.

```text
  Failed Bytex.Backtest.Tests.BacktestEngineTests.Venue_stamps_a_fill_with_the_time_the_run_delivered_the_quote_not_the_quotes_source_time [250 ms]
   Assert.Equal() Failure: Values differ
Expected: 2025-01-01T00:00:01.5000000Z
Actual:   2025-01-01T00:00:01.1000000Z
```

### PR

## What and why

The engine runs its clock and orders data by `CreatedTime`, and book data is already matched at the clock time, but the simulated venue matched quotes, trades and bars at their `EventTime`. On recorded data where the two differ (Tardis exchange vs local timestamps), a resting order could fill - and its position open - at a time before the order was accepted.

`OrderMatchingEngine.ProcessQuote/ProcessTrade/ProcessBar` now take `_now` from `CreatedTime`, and `SimulatedExchange.ProcessQuoteTick/ProcessTradeTick/ProcessBar` pass `CreatedTime` to `ProcessDueCommands` and `CheckMargin`. In a backtest that is the clock time the element is dispatched at; in the sandbox it is the local receive time, the same clock orders are stamped with. Data whose two times are equal (all existing fixtures, CSV imports, history bars) behaves exactly as before.

Closes #ISSUE

## Tests

- New `BacktestEngineTests.Venue_stamps_a_fill_with_the_time_the_run_delivered_the_quote_not_the_quotes_source_time` (tests/Bytex.Backtest.Tests/BacktestEngineTests.cs). Without the fix the fill is stamped 1100 ms, before the order was accepted at 1200 ms.
- `dotnet test tests/Bytex.Backtest.Tests` passes (730); the sandbox tests in `tests/Bytex.Live.Tests` (`~Sandbox`, 27) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## resolver-timeout

Branch: https://github.com/Sireadell/bytex/tree/sireadell-resolver-timeout

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-resolver-timeout?expand=1

### Issue

TITLE: VenueFamilyResolver gives up when one family's request times out, instead of asking the next family

`VenueFamilyResolver.ResolveAsync` asks each family of a venue for an id and is meant to pass over a family that could not be asked ("a venue being briefly unreachable must not read as an instrument that does not exist"). The catch at `src/Bytex.Core/Adapters/VenueFamilyResolver.cs:73` is:

```csharp
catch (Exception e) when (e is not OperationCanceledException)
```

An HTTP timeout is an `OperationCanceledException`: `HttpClient` throws `TaskCanceledException` when its `Timeout` (30 s by default in `HttpClientWrapper`) elapses, and `HttpClientWrapper` rethrows it after its last retry (`src/Bytex.Live/Network/HttpClientWrapper.cs:224`, filtered on `!ct.IsCancellationRequested`, i.e. the caller did not cancel). So a family that times out escapes the catch: `ResolveAsync` throws a cancellation the caller never asked for, and the families after it are never asked.

Example (KuCoin, `XBTUSDT-PERP`): the spot family times out, the futures family lists the contract. Expected, as for the existing 500 case in `A_family_that_could_not_be_asked_does_not_count_as_a_no`: the futures match. Actual: `TaskCanceledException`.

Test: `A_family_whose_request_timed_out_does_not_count_as_a_no_or_as_a_cancel` in `tests/Bytex.Adapters.Tests/VenueFamilyResolverTests.cs`. Its spot provider fails with the exception HttpClient throws on timeout. The caller's token is not cancelled.

```text
Failed Bytex.Adapters.Tests.VenueFamilyResolverTests.A_family_whose_request_timed_out_does_not_count_as_a_no_or_as_a_cancel [21 ms]
 System.Threading.Tasks.TaskCanceledException : The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing.
---- System.TimeoutException : The operation was canceled.
   at Bytex.Core.Adapters.VenueFamilyResolver.ResolveAsync(MarketKey marketKey, CancellationToken ct) in src/Bytex.Core/Adapters/VenueFamilyResolver.cs:line 71
```

Related but different: #453 / PR #454 change the same catch so that a failed lookup is rethrown when no family finds the instrument. They still let a timeout escape as a cancellation and skip the remaining families, which is what this report is about.

### PR

## What and why

`VenueFamilyResolver.ResolveAsync` let every `OperationCanceledException` out of its per-family catch. An HTTP timeout is one (`HttpClient` throws `TaskCanceledException`, and `HttpClientWrapper` rethrows it after its retries), so a single family that timed out ended the lookup with a cancellation the caller never asked for, and the family that holds the instrument was never asked.

The filter now rethrows a cancellation only when the caller's own token is cancelled, which is the same test `HttpClientWrapper` already uses to tell a timeout from a cancel. A cancelled token still stops the loop, both here and at `ct.ThrowIfCancellationRequested()` before each family.

Closes #ISSUE

## Tests

`A_family_whose_request_timed_out_does_not_count_as_a_no_or_as_a_cancel` (`tests/Bytex.Adapters.Tests/VenueFamilyResolverTests.cs`) fails on main with the `TaskCanceledException` and passes with the fix. Full `Bytex.Adapters.Tests` passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---
