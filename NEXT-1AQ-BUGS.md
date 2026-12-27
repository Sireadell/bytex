# 2 more ByteX bugs ready to post (round 68, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27). Both LOW, no exchange keys needed.

- trailing-stop-through-market: LOW. The backtest venue rejects a plain stop whose trigger is already reached, but accepts and fills a trailing stop with the same explicit trigger. Near own #2441 (amend path for plain stops), different code path.
- journal-record-day: LOW. The live node journal files a record under the day it was written, not the day of its own timestamp, so a day read can miss or gain records across midnight UTC. PR #5404 also edits WriteLoop.

---

## trailing-stop-through-market

Branch: https://github.com/Sireadell/bytex/tree/sireadell-trailing-stop-through-market

### Issue

TITLE: Simulated venue accepts a trailing stop whose explicit trigger is already through the market and fills it at once, while it refuses a stop with the same trigger

With `RejectStopOrdersAtMarket = true` (the default; docs/concepts/backtesting.md: "reject stops whose trigger is already through the market"), `OrderMatchingEngine.SubmitOrder` refuses a new stop whose trigger is already reached. The check only looks at `StopMarket` and `StopLimit` (src/Bytex.Backtest/OrderMatchingEngine.cs:666 on 1aa9c57). A `TrailingStopMarket` or `TrailingStopLimit` submitted with an explicit `triggerPrice` skips it: `InitializeTrailing` (line 711) keeps the given trigger, and `MatchOrder(order, aggressive: true)` (line 719) triggers it on arrival and fills it at the market.

Example: quote 100.00 / 100.10, then a sell trailing stop, offset 1.00, `triggerPrice` 101.00. A sell stop triggers when the bid falls to its trigger; the bid 100.00 is already below 101.00. The same applies to a buy at 99.00 or at the ask (100.10), and to a sell at the bid (100.00).

- Expected: `Rejected` with "already through the market" and no fill, which is what `StopMarket` with trigger 101.00 gets (`Stop_order_whose_trigger_is_already_through_the_market_is_rejected_on_arrival`).
- Actual: `Filled` at once, at 100.00 for the sell example.

A strategy that sets a trailing stop's first trigger from a stale price is filled straight away instead of being told the stop is wrong. The same mistake on a plain stop is refused.

Test: `StopAndTouchOrderTests.Trailing_stop_whose_explicit_trigger_is_already_through_the_market_is_rejected_on_arrival` (tests/Bytex.Backtest.Tests/StopAndTouchOrderTests.cs), 4 cases, each with a trailing stop-market and a trailing stop-limit.

```text
Failed StopAndTouchOrderTests.Trailing_stop_whose_explicit_trigger_is_already_through_the_market_is_rejected_on_arrival(side: Sell, trigger: 100)
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Rejected
Actual:   Filled
Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4
```

Related but different: #2441 (a plain stop amended through the market), #4060 (activation price not checked by OrderPolicy), #660 (ModifyOrder triggering an unactivated trailing stop).

### PR

## What and why

Closes #ISSUE.

With `RejectStopOrdersAtMarket` on, the simulated venue refused a new stop-market or stop-limit whose trigger was already reached. A trailing stop submitted with an explicit trigger price skipped that check, so it was accepted and filled at once.

`OrderMatchingEngine.SubmitOrder` now runs the same check for `TrailingStopMarket` and `TrailingStopLimit` orders that carry a trigger price. A trailing stop still waiting for its activation price is not checked on arrival, because its trigger is not live until the activation price is reached.

## Tests

- `StopAndTouchOrderTests.Trailing_stop_whose_explicit_trigger_is_already_through_the_market_is_rejected_on_arrival`: 4 cases (buy and sell, at and through the touch), each with a trailing stop-market and a trailing stop-limit. All 4 fail on main (`Expected: Rejected, Actual: Filled`) and pass with the fix.
- `StopAndTouchOrderTests.Trailing_stop_still_waiting_for_its_activation_price_is_not_judged_against_the_market_on_arrival`: a dormant trailing stop with an explicit trigger is still accepted.
- `dotnet test tests/Bytex.Backtest.Tests`: 1008 passed. `dotnet test tests/Bytex.Live.Tests` (the sandbox uses the same engine): 428 passed, 10 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally (Backtest.Tests and Live.Tests run)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (not applicable: no contract change)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (not applicable: none)


---

## journal-record-day

Branch: https://github.com/Sireadell/bytex/tree/sireadell-journal-record-day

### Issue

TITLE: NodeStore files journal lines by the day the writer reaches them, so Read(from, to) misses or adds records around midnight UTC

**What happens**

`NodeStore.Read(DateOnly? from, DateOnly? to)` returns "everything the journal holds for the given days" by picking `journal/yyyy-MM-dd.jsonl` files by name. But the background writer names the file from `DateTime.UtcNow` at the moment it writes, not from the record's own `Ts` (`src/Bytex.Live/Persistence/NodeStore.cs:139`), and then drains every queued line into that same file (`:142-146`).

So when the queue is behind across midnight UTC, records stamped 23:59:59 land in the next day's file, and a drain that starts before midnight keeps writing records stamped after midnight into the old day's file. A daily audit or reconciliation of the journal (`Read(day, day)`) then drops fills and order events from the end of the day it asked for and returns some from the neighbouring day.

**Expected vs actual**

A record with `Ts = 2021-03-04T23:59:59.999Z` is a record of 4 March UTC, so `Read(2021-03-04, 2021-03-04)` should return it, and the one stamped `2021-03-05T00:00:00.001Z` belongs to 5 March. On main both are written to today's file, so both reads come back empty.

**Test**

`NodeStoreTests.A_journal_record_is_read_back_under_the_UTC_day_of_its_own_timestamp` in `tests/Bytex.Live.Tests/NodeStoreTests.cs` appends those two records, flushes, and reads each day. On main 1aa9c57:

```text
  Failed Bytex.Live.Tests.NodeStoreTests.A_journal_record_is_read_back_under_the_UTC_day_of_its_own_timestamp [71 ms]
  Error Message:
   Assert.Equal() Failure: Collections differ
                                                            ↓ (pos 0)
Expected: <generated>                                      ["before midnight"]
Actual:   IEnumerableSelectIterator<JournalRecord, string> []
```

Related but different: #5403 (missing journal directory and Prune overflow), #3180 / #4590 (damaged journal lines).

### PR

## What and why

`NodeStore` chose a journal file from the wall-clock day at the moment its writer reached a line, while `Read(from, to)` selects files by day. Lines queued before midnight UTC and written after it, or drained in one batch across it, were filed under the wrong day, so `Read` dropped or added records at the edges of a day.

Each line now carries the UTC day of its own `Ts` from `Append`, and the writer opens that day's file, switching files when the next queued line belongs to another day. Write order is unchanged.

Closes #ISSUE

## Tests

`NodeStoreTests.A_journal_record_is_read_back_under_the_UTC_day_of_its_own_timestamp` appends records either side of midnight UTC and reads each day back. It fails on main (both days read back empty) and passes with the fix. The full `Bytex.Live.Tests` project passes (429 passed, 10 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
