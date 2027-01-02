# 3 more ByteX bugs ready to post (round D27l, on Engine 1.0.1)

Jan 2 update: upstream main is now Engine 1.0.2 (3019939). paper-checkpoint-start-retry and held-trailing-release-basis were rebased onto it and their tests still fail on 1.0.2 main without the fix. warmup-end-tied-live-bar is FIXED in 1.0.2: do not post it (held).

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: paper-checkpoint-start-retry, held-trailing-release-basis, warmup-end-tied-live-bar. paper-checkpoint-start-retry: name #543 as related (same guard on the config Restore path). held-trailing-release-basis: post after held-take-profit-bar-move (NEXT-D27K) and name it and #2123 as related; both touch OrderMatchingEngine.SubmitOrder, so rebase if they conflict. warmup-end-tied-live-bar: name #5615 and #648 as related; the test calls the internal RequestEnd through reflection because the backtest data client compares request ends with receipt time, say so in the PR.

---

## paper-checkpoint-start-retry

Branch: https://github.com/Sireadell/bytex/tree/sireadell-paper-checkpoint-start-retry

PR title: fix(live): let a paper node restored from its checkpoint start again after a failed start

### Issue

TITLE: Paper node with a durable checkpoint cannot start again after a failed start: the retry rejects its own restored orders as "preexisting state"

A `TradingNode` whose start fails disconnects what had connected and leaves the node to be started again (`AbandonStartAsync`, src/Bytex.Live/TradingNode.cs:629-680: "a caller may well try to start again"). A durable Paper venue breaks that retry.

`SandboxExecutionClient.ConnectAsync` (src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:254) calls `RestoreCheckpoint()` on every connect, and `RestoreCheckpoint` (src/Bytex.Live/Sandbox/SandboxExecutionClientDurability.cs:60) has no guard for a checkpoint it already restored. The first try puts the checkpoint's orders and positions into the cache and the simulated venue. When anything later in the start fails (here a second execution client that is briefly unreachable), the retry reads the checkpoint again, finds those same orders in the cache and throws at line 100.

Expected: the second `StartAsync` succeeds with the restored resting order, as it does for a paper node without a store and for the config `Restore` path (which guards with `_restored`, the fix for #543). Actual: `InvalidDataException`, every retry, until the process is restarted.

Test: `SandboxCheckpointTests.A_paper_node_restored_from_its_checkpoint_can_start_again_after_a_failed_start`

```text
  Error Message:
   System.IO.InvalidDataException : Sandbox host checkpoint has duplicate/foreign or preexisting state.
  Stack Trace:
     at Bytex.Live.Sandbox.SandboxExecutionClient.RestoreCheckpoint() in src/Bytex.Live/Sandbox/SandboxExecutionClientDurability.cs:line 100
   at Bytex.Live.Sandbox.SandboxExecutionClient.ConnectAsync(CancellationToken ct) in src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:line 254
   at Bytex.Live.TradingNode.StartAsync(CancellationToken ct) in src/Bytex.Live/TradingNode.cs:line 564
   at Bytex.Live.Tests.SandboxCheckpointTests.A_paper_node_restored_from_its_checkpoint_can_start_again_after_a_failed_start() in tests/Bytex.Live.Tests/SandboxCheckpointTests.cs:line 156
```

Related but different: #543 (retry of the config `Restore` path started flat; fixed with `_restored`, this is the durable checkpoint path), #246 (AbandonStartAsync cleanup of journal/clients), #4339 (checkpoint with offsetting positions).

### PR

## What and why

`RestoreCheckpoint` now returns when it has already restored the checkpoint, so a retry of a failed `TradingNode.StartAsync` reuses the state the first try put into the cache and venue instead of reading the file again and refusing that state as foreign. Same guard the config `Restore` path already has (`_restored`).

Closes #ISSUE

## Tests

`SandboxCheckpointTests.A_paper_node_restored_from_its_checkpoint_can_start_again_after_a_failed_start`: saves a resting limit, restarts with a second execution client that fails its first connect, starts again, and checks the order is restored once and still fills at the venue. Fails on main with `InvalidDataException`.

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

## held-trailing-release-basis

Branch: https://github.com/Sireadell/bytex/tree/sireadell-held-trailing-release-basis

PR title: fix(backtest): trail a released OTO child from its parent's fill inside a bar move

### Issue

TITLE: Backtest: a trailing stop held for its OTO entry starts trailing from the bar's next anchor, not from the entry fill, so a move through it inside the same bar never triggers it

When an OTO entry fills partway through a bar's price path (OhlcPath), its held trailing-stop child is released at the anchor the move reaches, and `OrderMatchingEngine.InitializeTrailing` (src/Bytex.Backtest/OrderMatchingEngine.cs:1711, called from SubmitOrder at :711) takes its basis from the current bid/ask, i.e. that later anchor. The part of the move between the entry fill and the anchor is lost.

Example: buy limit 100 with an OTO child sell trailing stop, offset 2.00; bar O 104, H 104.5, L 95, C 96 (path 104 -> 104.5 -> 95 -> 96).
- Expected: the entry fills at 100 on the fall; the trail starts at 100 - 2 = 98; the fall continues to 95, so the stop triggers and fills at 98, exactly as a plain stop-market child at 98 released the same way does today (the #2123 handling: SubmitOrder skips the at-market check for held legs and FillStopMarket fills at the trigger in a continuous move).
- Actual: the trail starts at 95 - 2 = 93, ratchets to 94 at the close, never triggers; the position stays open with the stop Accepted.

Test: `ContingentOrderTests.A_held_trailing_stop_starts_where_its_entry_filled_inside_a_bar_move` (StopMarket case passes on main as the control, TrailingStopMarket fails).

```text
[xUnit.net 00:00:00.66]     Bytex.Backtest.Tests.ContingentOrderTests.A_held_trailing_stop_starts_where_its_entry_filled_inside_a_bar_move(exitType: TrailingStopMarket) [FAIL]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Accepted
  Stack Trace:
     at Bytex.Backtest.Tests.ContingentOrderTests.A_held_trailing_stop_starts_where_its_entry_filled_inside_a_bar_move(OrderType exitType) in tests/Bytex.Backtest.Tests/ContingentOrderTests.cs:line 165
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2
```

Related but different: #2123 (held stop rejected when one move crosses entry and stop; fixed for stop-market/stop-limit only), #5805 (trailing stop with an explicit trigger already through the market at submit), #294 (trailing initialized before market data).

### PR

## What and why

A held OTO child is released inside the parent's fill, while a bar's path is between anchors. A trailing child was initialized from the current anchor, so it trailed from a price the move reached after the entry filled. SimulatedExchange now passes the parent's last fill price to `ProcessOrder` (same market only); when a held leg is released during a continuous move and trails bid/ask or last, `InitializeTrailing` starts from that price, then `UpdateTrailing` ratchets it to the anchor if the move went its way. A move against it now triggers it at its trigger, as a held stop-market already does. Internal members only; no public API change.

Closes #ISSUE

## Tests

`ContingentOrderTests.A_held_trailing_stop_starts_where_its_entry_filled_inside_a_bar_move`: the TrailingStopMarket case fails without the fix (stays Accepted), the StopMarket case is the control.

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

## warmup-end-tied-live-bar

Branch: https://github.com/Sireadell/bytex/tree/sireadell-warmup-end-tied-live-bar

PR title: fix(documents): keep a bar closing with the first live bar out of the warm-up request

### Issue

TITLE: Document warm-up requests the primary bar that closes with the first live bar when that bar is of another bar type, so the bar is replayed as warm-up and never traded

A document with two bar types (say a 2-minute primary and a 1-minute secondary) closes both at the same boundary T. When the first live bar to arrive is the secondary one, `OnBar` holds it back and sends the history requests with it (`DocumentStrategy.cs:499`, `:682`). `WarmupPlan.RequestEnd` (`src/Bytex.Documents/Runtime/Warmup.cs:138`) leaves out the live bar only for its own bar type. For the primary it still ends at the latest boundary before now, T - 1 ms, and venues read `end` against a candle's open time, so the primary candle opening at T - 2m (closing at T) is fetched as history.

That bar is then evaluated as a warm-up frame: actions are only primed and nothing is placed. When its live copy arrives, `ProcessBar` drops it as already seen (`DocumentStrategy.cs:565`). A signal that rises on bar T is never traded, and since the warm-up already primed the action, the next bar does not see a rising edge either.

Expected, for primary step 2m, now = T + 0.5 s, first live bar = 1m bar closing at T = minute 10: the last candle wanted closes at minute 8 (opens at 6), so end = 00:07:59.999. Actual: 00:09:59.999, which takes the candle opening at minute 8.

Test: `WarmupAndSnapshotTests.A_live_bar_of_another_bar_type_keeps_the_bar_closing_with_it_out_of_the_history_request`

```text
Assert.Equal() Failure: Values differ
Expected: 1970-01-01T00:07:59.9990000Z
Actual:   1970-01-01T00:09:59.9990000Z
```

Related but different: #5615 (week/month alignment of RequestEnd), #648 (non-time series in RequestEnd), #1353 (held-back tie order in FinishWarmup), #3186 (future CreatedTime candles in warm-up).

### PR

## What and why

`WarmupPlan.RequestEnd` kept the waiting live bar out of the history request only for that bar's own bar type. When the first live bar is a secondary one, the primary bar closing at the same moment was fetched as history, evaluated as a warm-up frame (no orders) and its live copy dropped as a duplicate, so the strategy never acted on it. Every bar type's request now ends before the live bar's close. For the live bar's own type this is the same boundary as before.

Closes #ISSUE

## Tests

`WarmupAndSnapshotTests.A_live_bar_of_another_bar_type_keeps_the_bar_closing_with_it_out_of_the_history_request` fails without the fix (end 00:09:59.999 instead of 00:07:59.999). Bytex.Documents.Tests: 636 passed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

