# 2 more ByteX bugs ready to post (round 23, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 22). Impact: session-open-window MEDIUM, bitget-overlapping-spot-amend LOW.

---

## session-open-window

Branch: https://github.com/Sireadell/bytex/tree/sireadell-session-open-window

### Issue

TITLE: cond.time.session "open" includes the bar that closes at the session start and leaves out the Nth opening bar

Since 1.0.1, `SessionPhaseNode` (`src/Bytex.Documents/Catalog/Types/ConditionNodes.cs:548` on 1aa9c57) decides the `"open"` phase for time bars with

```csharp
bool opening = barNanos > 0 ? sinceStart.Ticks * 100L < bars * (decimal)barNanos : _barsSinceStart <= bars;
```

`now` is `BarMath.Time(ctx.Bar)`, the bar's close stamp. The bar stamped exactly at `start` traded in the interval before the session opened, yet it gets `sinceStart == 0` and counts as the first opening bar. The Nth bar inside the session closes N intervals after the start, so `<` drops it.

The close phase in the same release counts close-stamped bars correctly (the bar stamped at `end` is the last bar, test `Opening_and_closing_windows_contain_exactly_the_requested_bars`), and `BarMath.SessionTime` puts a bar closing on a boundary into the session that just finished. The open phase is the one place that still reads the stamp as an open time.

**Expected** (start 08:00, `bars: 2`, minute bars): the bars that traded 08:00-08:01 and 08:01-08:02, stamped 08:01 and 08:02.
**Actual:** 08:00 and 08:01. The first is the 07:59-08:00 bar. On hourly bars an opening-range entry fires an hour before the session opens, and the second opening bar never qualifies.

Test `Open_window_starts_with_the_first_bar_that_closes_inside_the_session` in `tests/Bytex.Documents.Tests/NodeBoundaryTests.cs`:

```text
Failed Bytex.Documents.Tests.NodeBoundaryTests.Open_window_starts_with_the_first_bar_that_closes_inside_the_session
  Error Message:
   Assert.Equal() Failure: Collections differ
           ↓ (pos 0)
Expected: [481, 482]
Actual:   [480, 481]
           ↑ (pos 0)
```

Related but different: #730/#731 (close phase, fixed in 1.0.1), #2166 (open phase true again on re-entry), #849/#857 (level.session boundary bar).

### PR

## What and why

Closes #ISSUE

`cond.time.session` with `phase: "open"` now counts the first N bars that close inside the session: for time bars the elapsed time since the start must be above zero and at most `bars` intervals. Time bars are close-stamped, so the bar stamped at the start traded before the session, and the Nth opening bar closes exactly N intervals after the start. This matches the close phase and `BarMath.SessionTime`. Bars that are not time-aggregated keep their bar count.

`Open_window_is_measured_from_session_start_even_when_inactive` asserted that the 08:00-stamped minute bar (07:59-08:00) is in the window. It now checks the 08:01 bar on both days; what it tests (time since start, day rollover) is unchanged.

## Tests

`NodeBoundaryTests.Open_window_starts_with_the_first_bar_that_closes_inside_the_session` fails without the fix (`Expected: [481, 482]`, `Actual: [480, 481]`) and passes with it. `Bytex.Documents.Tests`: 636 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## bitget-overlapping-spot-amend

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-overlapping-spot-amend

### Issue

TITLE: Bitget spot: an amend sent while an earlier replacement is unanswered is dropped without OrderModifyRejected

**What happens**

`BitgetExecutionClient.ModifyOrderAsync` (spot) refuses a second amend of an order whose previous cancel-replace has not been answered yet by throwing `InvalidOperationException("The previous spot replacement is still pending.")` (src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:917 on 1aa9c57). `OrderCoordinator.Route` only logs a faulted client task, so no order event is produced. The strategy that sent the amend is never told it was not sent; the order later shows the first amend's price as if the second had never been asked for. Back-to-back amends are a normal pattern here (see #154).

Every other refusal in the same method (no quantity or price, unknown instrument, venue error) produces `OrderModifyRejected`.

**Expected vs actual**

- Expected: the second `ModifyOrder` produces `OrderModifyRejected` for that order, no second request is sent, and the first replacement is still confirmed with `OrderUpdated` when its new leg is pushed.
- Actual: `ModifyOrderAsync` throws, no event is emitted.

Note for the fix: emitting `OrderModifyRejected` alone is not enough. It returns the order from `PendingUpdate` to `Accepted` (Order.Apply), and the stream handler only confirms an amend while the order is `PendingUpdate` (line 431), so the first replacement's `live` push would then come out as `OrderAccepted` and the engine would keep the old price.

**Test**

`BitgetExecutionClientTests.Spot_amend_during_an_unanswered_replacement_is_reported_as_rejected` (tests/Bytex.Adapters.Tests/Bitget/BitgetExecutionClientTests.cs). It holds the first cancel-replace request open on the stub server, then sends a second amend.

```text
Assert.Null() Failure: Value is not null
Expected: null
Actual:   System.InvalidOperationException: The previous spot replacement is still pending.
   at Bytex.Adapters.Bitget.BitgetExecutionClient.ModifyOrderAsync(ModifyOrder command, CancellationToken ct) in src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:line 917
```

Related but different: #3016 (a fill during a cancel-replace confirms the amend with the original values) and #886 (cancelled push for the replaced order). This is about a second amend sent while the first is unanswered. The fix touches the same confirmation code as PR #3017, so one of the two may need a rebase.

### PR

TITLE: fix(bitget): refuse an amend during a pending spot replacement with OrderModifyRejected

## What and why

A spot amend sent while the venue has not yet answered the order's previous cancel-replace threw `InvalidOperationException` out of `ModifyOrderAsync`. The coordinator only logs that, so the strategy never learned that the amend was dropped.

- The second amend is now refused with `OrderModifyRejected`, and no request is sent, as for the method's other refusals.
- That refusal returns the order from `PendingUpdate` to `Accepted`. So the stream handler now also confirms an amend on the first push of the replacement leg: the active spot id, with a venue order id the order does not have yet. Without this, the first replacement would be reported as `OrderAccepted` and the engine would keep the old price.

Closes #ISSUE

## Tests

`BitgetExecutionClientTests.Spot_amend_during_an_unanswered_replacement_is_reported_as_rejected` holds the first cancel-replace open on the stub server and sends a second amend. It checks that the second amend is rejected with no second request, and that the first replacement's push still produces `OrderUpdated` with venue id 2 and price 95. Without the fix it fails with the thrown `InvalidOperationException`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally (Bytex.Adapters.Tests: 2510 passed, 5 skipped)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
