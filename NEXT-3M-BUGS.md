# 3 more ByteX bugs ready to post (round 24 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (source identical to 9a6856b). Commit messages say 'Fixes #ISSUE' until the issue number exists. All three tests fail on 1aa9c57 (checked Dec 23). Impact: cancel-timeout-rejected MEDIUM, vwap-bands-restart LOW-MEDIUM, tardis-late-pre-window-delta LOW-MEDIUM.

---

## cancel-timeout-rejected

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cancel-timeout-rejected

### Issue

TITLE: Binance, Bitget, Bybit and KuCoin leave an order PendingCancel for good when the cancel request times out

**What happens**

When the cancel request times out, the order is left in PendingCancel. No `OrderCancelRejected` arrives, and the engine drops every later cancel for that order. If the cancel never reached the venue, the order stays live and the strategy can't cancel it again.

After its last retry, `HttpClientWrapper.SendAsync` rethrows the timeout as a `TaskCanceledException`. `OrderCoordinator.Route` calls the client with `CancellationToken.None` (OrderCoordinator.cs:829), so this cancellation never comes from the caller. These cancel handlers still filter it out:

- BinanceExecutionClient.cs:896
- BitgetExecutionClient.cs:1007
- BybitExecutionClient.cs:573
- KucoinExecutionClient.cs:661
- KucoinFuturesExecutionClient.cs:615

All five use `catch (Exception e) when (e is not OperationCanceledException)`. The exception escapes after `OrderPendingCancel`. `OrderCoordinator.PrepareCancel` (OrderCoordinator.cs:500) and `Strategy.CancelOrder` (Strategy.cs:355) then refuse further cancels while the order is PendingCancel.

**Expected**

docs/design/0005-adapter-sdk.md asks adapters to "translate HTTP/WS errors into ... `CancelRejected`". Engine 1.0.1 already does this on Gate, Gate futures, Kraken, Kraken futures, OKX and Hyperliquid with `when (e is not OperationCanceledException || !ct.IsCancellationRequested)`. Binance's own `SubmitOrderAsync` also treats `OperationCanceledException && !ct.IsCancellationRequested` as a transport failure. These five cancel paths were left out.

Related but different: #152 covered refusals that were swallowed on other clients and does not cover timeouts. #1577 is the same timeout problem on the data-request side, and #1292 is about reconciliation after a lost answer.

**Test**

`CancelTimeoutTests.A_cancel_that_times_out_is_rejected_rather_than_left_pending` in tests/Bytex.Adapters.Tests/CancelTimeoutTests.cs. The offline transport throws the same timeout `TaskCanceledException` that HttpClient throws. The test expects `OrderPendingCancel` followed by `OrderCancelRejected`. On 1aa9c57 all five cases fail:

```text
Failed ...A_cancel_that_times_out_is_rejected_rather_than_left_pending(venue: "binance")
Assert.Collection() Failure: Mismatched item count
Collection:     [OrderPendingCancel { ... MarketKey = bx-market:v2/BINANCE/BTCUSDT, ClientOrderId = O-1, ... }]
Expected count: 2
Actual count:   1
(same for "bitget", "bybit", "kucoin", "kucoin-futures")
Failed!  - Failed:     5, Passed:     0, Skipped:     0, Total:     5
```

### PR

## What and why

When an HTTP cancel request times out, the Binance, Bitget, Bybit, KuCoin spot and KuCoin futures execution clients leave the order in PendingCancel with no `OrderCancelRejected`. The engine then drops every later cancel for that order.

The cause is the catch filter `e is not OperationCanceledException`. An HttpClient timeout is a `TaskCanceledException`, and the coordinator always passes `CancellationToken.None`. This PR changes the filter in those five `CancelOrderAsync` methods to `e is not OperationCanceledException || !ct.IsCancellationRequested`. That is the same guard 1.0.1 already uses on Gate, Kraken, OKX and Hyperliquid. A cancellation the caller really asked for still propagates.

Closes #ISSUE

## Tests

`CancelTimeoutTests.A_cancel_that_times_out_is_rejected_rather_than_left_pending` is a theory over binance, bitget, bybit, kucoin and kucoin-futures. Each case drives `CancelOrderAsync` through the offline transport, which throws HttpClient's timeout `TaskCanceledException`. The test expects `OrderPendingCancel` followed by `OrderCancelRejected`. All five cases fail without the fix. `dotnet test tests/Bytex.Adapters.Tests` passes: 2514 passed, 5 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## vwap-bands-restart

Branch: https://github.com/Sireadell/bytex/tree/sireadell-vwap-bands-restart

### Issue

TITLE: level.vwapBands restarts its daily VWAP from the warm-up bars after a node restart

**What happens**

`level.vwapBands` is documented as a *daily* VWAP: it sums typical price x volume from the start of the UTC day (`VwapBandsNode`, `src/Bytex.Documents/Catalog/Types/LevelNodes.cs:360` on 1aa9c57). It is not an `IStatefulNode`, so nothing of that sum is saved. When a node restarts, the restored strategy keeps its other node state and its warm-up only refills levels, and that warm-up is sized by lookbacks, not by the day: `3 x (period + 1)` bars for this node (153 by default), never more than 1000. On a 1m chart restarted mid-afternoon the VWAP, and both bands, now start ~2.5 hours ago instead of at 00:00 UTC, so a band fade or reclaim trades against a different line than a run that never stopped.

In 1.0.1 `level.session`, the node that shares the same day anchor (and the midnight test `A_midnight_close_is_in_the_session_that_just_finished`), became stateful with a guard against bars it has already seen. `level.vwapBands` was left out.

**Expected vs actual**

Bars with typical prices 6 and 8 (volume 1), restart, then the warm-up replays bar 2 and bar 3 closes at 13.
- Expected (uninterrupted run): (6 + 8 + 13) / 3 = 9
- Actual: the node cannot be saved; a fresh node fed the replayed bars gives (8 + 13) / 2 = 10.5

**Test**

`NodeBoundaryTests.Daily_vwap_continues_across_restart_and_warmup_replay` in `tests/Bytex.Documents.Tests/NodeBoundaryTests.cs`, using the same `NodeHarness.Restart` path as `Level_state_continues_across_restart`.

```text
  Failed Bytex.Documents.Tests.NodeBoundaryTests.Daily_vwap_continues_across_restart_and_warmup_replay [87 ms]
  Error Message:
   Assert.IsAssignableFrom() Failure: Value is an incompatible type
Expected: typeof(Bytex.Documents.Runtime.IStatefulNode)
Actual:   typeof(Bytex.Documents.Catalog.Types.LevelNodes+VwapBandsNode)
```

Related but different: #1538 (session, swing, prevBar state), #849 (midnight boundary), #1140 / #1297 (deviation window and band maths).

### PR

## What and why

`level.vwapBands` keeps a daily VWAP (price x volume summed from 00:00 UTC) but was not a stateful node, so after a node restart its VWAP and bands were rebuilt only from the warm-up bars, a few hours at most. It now implements `IStatefulNode`, saving the day, the two sums, the deviation window and the last bar seen, and skips bars it has already counted so the warm-up replay after a restore does not add them twice. This is the same treatment `level.session` got in 1.0.1.

Closes #ISSUE

## Tests

`NodeBoundaryTests.Daily_vwap_continues_across_restart_and_warmup_replay` restarts the node between bars, replays an already-seen bar, and expects the uninterrupted VWAP (6 + 8 + 13) / 3 = 9. It fails on 1aa9c57 because the node cannot be saved.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## tardis-late-pre-window-delta

Branch: https://github.com/Sireadell/bytex/tree/sireadell-tardis-late-pre-window-delta

### Issue

TITLE: TardisDataClient.LoadBookDeltasAsync loses a pre-window book row that arrives after the window opened, leaving a removed level in the book

## What happens

`incremental_book_L2` files are in receiver order (the loader says so at `TardisDataClient.cs:396-397`), so a row stamped before `start` can come after the first row inside the window. Before the window opens, such rows go into the `previous` level map, which is emitted as snapshot `Add`s at the first in-window row. After that, the same branch (`TardisDataClient.cs:435-446` on 1aa9c57) still writes late pre-window rows into `previous` and `continue`s, but `previous` is never read again. The change is lost.

## Repro

Window starts at 500 ms. File (receiver order):

- 300 ms snapshot: bid 100 x 2, ask 101 x 2
- 600 ms: bid 100 -> 3
- exchange 450 ms, received 650 ms: ask 101 -> 0 (deleted)

## Expected vs actual

Replaying every row of the file in order (Tardis' reconstruction rule) gives bid 100 x 3 and no asks: the ask at 101 was deleted at 450 ms, before the window.

Actual: the loader emits ask 101 x 2 as part of the opening book and never removes it. The rebuilt book keeps a level the venue had removed, until something touches that price again, and a backtest can fill against it.

Test: `A_pre_window_row_received_after_the_window_opened_still_reaches_the_book` in `tests/Bytex.Adapters.Tests/Tardis/TardisDataClientTests.cs`.

```text
  Failed Bytex.Adapters.Tests.Tardis.TardisDataClientTests.A_pre_window_row_received_after_the_window_opened_still_reaches_the_book [127 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [BookLevel { Price = 101.00, Size = 2.000, Count = 1 }]
```

Related but different: #1018 (rows before `start` were all dropped; this is the late-row case of the fix for it), #741 (rows after a past-`end` row).

### PR

## What and why

`LoadBookDeltasAsync` keeps rows stamped before `start` in a level map and emits that map as the opening book at the first in-window row. Because the files are in receiver order, a pre-window row can arrive after that point; it was still written into the map, which is no longer read, so the change was lost and the rebuilt book kept a removed level.

Once the window has opened, a late pre-window row is now emitted like any other change, stamped with the time the opening book was emitted, so nothing is dated before `start` and it sorts after the opening book.

Closes #ISSUE

## Tests

`A_pre_window_row_received_after_the_window_opened_still_reaches_the_book` (TardisDataClientTests) replays the loader's deltas into an `OrderBook`. It fails without the fix (ask 101 x 2 still in the book) and passes with it. The whole `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
