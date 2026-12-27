# 2 more ByteX bugs ready to post (round 78, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27). Both MEDIUM.

- early-cancel-fill-first: a cancel that overtook its order is re-sent only on OrderAccepted; when the venue's first answer is a fill or a trigger, the remainder keeps working after the strategy cancelled it. Touches the same HandleOrderEvent area as #5825 (merges cleanly).
- binance-book-reseed-retry: after a reconnect, if the one fresh Binance depth snapshot fails, the book stays at its pre-drop levels for good. A gap in own #852's fix.

---

## early-cancel-fill-first

Branch: https://github.com/Sireadell/bytex/tree/sireadell-early-cancel-fill-first

### Issue

TITLE: A cancel owed on arrival is never sent when the order's first venue answer is a fill or a trigger

**What happens.** When a cancel overtakes its order, the venue refuses it and `OrderCoordinator.HandleOrderEvent` marks the cancel as owed (`src/Bytex.Core/Engines/OrderCoordinator.cs:902-907`). It sends it again only when the next event is an `OrderAccepted` (`:909`, `:936`). A fill returns early at `:910-914` and an `OrderTriggered` does not count.

An order that takes liquidity on arrival is often answered with a trade first: on Bybit the execution topic can beat the order topic, and the order message then generates no acceptance because the order is no longer `Submitted` (`src/Bytex.Adapters.Bybit/BybitExecutionClient.cs:284`). An acceptance that does come after the fill is refused, because `PartiallyFilled -> Accepted` is not a legal transition (`src/Bytex.Core/Model/Orders/Order.cs:546-551`). A stop that arrives through its trigger is answered with `OrderTriggered` and never gets an acceptance. In every case the owed cancel is dropped, and the remainder keeps working at the venue after its owner cancelled it.

**Expected.** The cancel is owed "to the order that is still coming" (comment at `:904`). Any venue answer that shows the order arrived and is open should settle it, as `OrderAccepted` does: a second `CancelOrder` is sent.

**Steps.** Limit buy 10, `OrderSubmitted`, `CancelOrder`, `OrderCancelRejected("not arrived")`, then a fill of 4 with venue id `V`, then `OrderAccepted("V")`. Same with a stop-limit and `OrderTriggered("V")`.

**Tests.** `tests/Bytex.Core.Tests/Engines/OrderCoordinatorRoutingTests.cs`: `Early_cancel_is_sent_when_the_venue_answers_with_a_fill_before_its_acceptance`, `Early_cancel_is_sent_when_the_venue_answers_with_a_trigger_before_its_acceptance`. On 1aa9c57:

```text
Failed Bytex.Core.Tests.Engines.OrderCoordinatorRoutingTests.Early_cancel_is_sent_when_the_venue_answers_with_a_trigger_before_its_acceptance [79 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
Failed Bytex.Core.Tests.Engines.OrderCoordinatorRoutingTests.Early_cancel_is_sent_when_the_venue_answers_with_a_fill_before_its_acceptance [38 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
```

Related, different: #2573 (the debt is never armed when the order is `PendingCancel`), #1275 (the pending-cancel flag is wiped before the refusal), #184 (ordering of the retry against the acceptance), #5824 (cancel-all overtaking an order in the simulator).

### PR

## What and why

Closes #ISSUE

`OrderCoordinator` sends a refused early cancel again only on `OrderAccepted`. An order whose first answer from the venue is a fill or a trigger never got the cancel. The acceptance after a fill is refused by the order state machine, and a triggered stop may never get one. The order stayed working after its owner cancelled it.

The owed cancel is now settled by any of `OrderAccepted`, `OrderTriggered` or `OrderFilled` once the order is open. The fill path, which returned early, now runs the same check after `HandleFill`. The debt is kept if the event was refused and the order is still not open. A fill that completes the order still clears it, as before. No public API change.

## Tests

- New: `OrderCoordinatorRoutingTests.Early_cancel_is_sent_when_the_venue_answers_with_a_fill_before_its_acceptance` and `Early_cancel_is_sent_when_the_venue_answers_with_a_trigger_before_its_acceptance`. On main both fail with `Expected: 2, Actual: 1` (no second `CancelOrder`).
- `dotnet test tests/Bytex.Core.Tests`: 2063 passed, 0 failed.
- `dotnet test tests/Bytex.Backtest.Tests`: 1003 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## binance-book-reseed-retry

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-book-reseed-retry

### Issue

TITLE: BinanceDataClient never asks again when a book's snapshot fails after a reconnect, so the book stays frozen at its pre-drop levels

After a socket drop, `BinanceDataClient` replaces every subscribed book with a new `DepthStream` (no sequence) and asks `/api/v3/depth` (or `/fapi`, `/dapi`) for one fresh snapshot (`src/Bytex.Adapters.Binance/BinanceDataClient.cs:96-115` on 1aa9c57). If that single request fails (timeout, 5xx after retries, a 429/418 right after the reconnect), the catch at line 113 only logs "remains paused until a fresh snapshot is available". Nothing ever asks again. `HandleDepth` (lines 428-440) keeps buffering diffs into `Pending` while the sequence is unset, and after 4096 of them (about 7 minutes at 100 ms) sets `Overflow` and drops every diff after that.

No `Clear` is sent on the drop, so the strategy's book keeps the levels it had before the disconnect and never moves again, while the client reads as connected and quotes and trades keep flowing. Only another reconnect recovers it.

Expected (Binance "How to manage a local order book": buffer diffs, get a snapshot, apply diffs newer than `lastUpdateId`): a failed snapshot is requested again, and the book resumes from the new snapshot. Actual: one try only.

Test: `A_book_whose_snapshot_fails_after_a_reconnect_asks_again_instead_of_staying_frozen` in `tests/Bytex.Adapters.Tests/Binance/BinanceDataClientStreamTests.cs`. The stub answers the first depth call, fails the re-seed after the drop with a 400 once, then serves a snapshot with `lastUpdateId` 1027040. Diffs keep arriving on the new socket. A third depth request and then that snapshot are expected. On 1aa9c57 the depth endpoint is never called again:

```text
  Failed Bytex.Adapters.Tests.Binance.BinanceDataClientStreamTests.A_book_whose_snapshot_fails_after_a_reconnect_asks_again_instead_of_staying_frozen [16 s]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 3
Actual:   2
```

Related but different: #844 (no re-seed at all after a reconnect), #4688 (sequence gaps in the live stream), #1355 (a futures depth limit the venue refuses).

### PR

## What and why

Closes #ISSUE

After a reconnect, every Binance book is paused until a fresh REST snapshot arrives, and the client asked for that snapshot only once. If the request failed, the book stayed at its pre-drop levels for good, and later diffs were buffered and then dropped.

Now a failed re-seed sets a retry time on that book (one second on the client's clock). The first depth diff at or after that time asks for the snapshot again, one request at a time. If that request fails too, the next retry time is set. Buffered diffs newer than the new snapshot are applied as before. The initial subscribe path is unchanged: its failure still goes back to the caller.

## Tests

`BinanceDataClientStreamTests.A_book_whose_snapshot_fails_after_a_reconnect_asks_again_instead_of_staying_frozen`: the re-seed after a drop fails once, diffs keep arriving, and the book has to resume from a second snapshot. It fails without the fix (the depth endpoint is called 2 times, not 3). The whole `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
