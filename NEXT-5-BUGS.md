# 5 more ByteX bugs ready to post (drafts)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main a0e400c. Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream.

---

## journal-connect-account

Branch: https://github.com/Sireadell/bytex/tree/sireadell-journal-connect-account

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-journal-connect-account?expand=1

### Issue

TITLE: A node's journal never records the account balances its execution clients report as they connect

`TradingNode.JournalEvents` subscribes the journal to order, position and account events, and its comment (src/Bytex.Live/TradingNode.cs:713) says the journal keeps "everything a supervisor would need to explain a run afterwards: the orders, the positions, the account". `StartAsync` only calls it (line 514) after every data and execution client has connected (loop from line 498).

An execution client reports the account as it connects (`ExecutionClientBase.GenerateAccountState`, which `DispatchingExecutionSink` posts to the loop and `Portfolio` publishes on `events.account.*`, Portfolio.cs:94). By the time the journal subscribes, those reports have already been handled. With two execution clients it is certain for the first one: the start waits on the loop to start the second client, so the first client's report is published before the journal listens. With one client it is a race the journal usually loses.

Expected: the journal of a run holds an `accountEvent` / `AccountState` record for each account as it was reported at connect (the starting balances).
Actual: no account record until the first fill changes the balance; the starting balances are not in the journal at all.

Test: `NodeStoreTests.The_balances_an_execution_client_reports_as_it_connects_are_in_the_journal` (tests/Bytex.Live.Tests/NodeStoreTests.cs). Two fake execution clients on different venues; the journal is searched for the first one's (`FAKE-001`) `AccountState`. Fails on every run on main.

```text
[xUnit.net 00:00:01.04]     Bytex.Live.Tests.NodeStoreTests.The_balances_an_execution_client_reports_as_it_connects_are_in_the_journal [FAIL]
  Failed Bytex.Live.Tests.NodeStoreTests.The_balances_an_execution_client_reports_as_it_connects_are_in_the_journal [576 ms]
  Error Message:
   Assert.Contains() Failure: Filter not matched in collection
Collection: [JournalRecord { Ts = 2026-12-17T10:36:21.0573836Z, Kind = log, Topic = , Level = Information, Source = Bytex.Core.Engines.MarketDataService, Message = Registered data client FAKE-DATA, Payload =  }, JournalRecord { Ts = 2026-12-17T10:36:21.1108848Z, Kind = log, Topic = , Level = Information, Source = Bytex.Core.Engines.OrderCoordinator, Message = Registered execution client FAKE-EXEC for FAKE, Payload =  }, JournalRecord { Ts = 2026-12-17T10:36:21.1124327Z, Kind = log, Topic = , Level = Information, Source = Bytex.Core.Engines.OrderCoordinator, Message = Registered execution clien
  Stack Trace:
     at Bytex.Live.Tests.NodeStoreTests.The_balances_an_execution_client_reports_as_it_connects_are_in_the_journal() in tests/Bytex.Live.Tests/NodeStoreTests.cs:line 200
   at Bytex.Live.Tests.NodeStoreTests.The_balances_an_execution_client_reports_as_it_connects_are_in_the_journal() in tests/Bytex.Live.Tests/NodeStoreTests.cs:line 200
--- End of stack trace from previous location ---
```

### PR

## What and why

`TradingNode.StartAsync` subscribed the journal only after every client had connected, so the `AccountState` an execution client reports at connect (the starting balances) was published before anything was listening and never reached the journal. The journal is now subscribed before the first client connects.

It is subscribed once per node (`_journalTopics` is empty), so a start that is tried again after a failure, now that the subscription comes earlier, does not journal every event twice.

Closes #ISSUE

## Tests

`NodeStoreTests.The_balances_an_execution_client_reports_as_it_connects_are_in_the_journal` fails on main (no `AccountState` for the first client's account in the journal) and passes with the fix. The order is forced by the loop, not by timing: the first client's report is handled before the second client is started. Full `Bytex.Live.Tests` passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## store-append-after-dispose

Branch: https://github.com/Sireadell/bytex/tree/sireadell-store-append-after-dispose

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-store-append-after-dispose?expand=1

### Issue

TITLE: NodeStore.Append throws ObjectDisposedException after the store is disposed, so any log line through a node's loggers throws once the node is disposed

A node with a `Store` wraps its logger factory in `JournalLoggerFactory`, so every logger it hands out (its own, the engines', and the data and execution clients' through `TradingRuntimeServices.LoggerFactory`) appends each Information-or-worse line to the journal. `TradingNode.DisposeAsync` disposes the store, but the clients are not disposed with the node and their own threads can still log.

`NodeStore.Append` (src/Bytex.Live/Persistence/NodeStore.cs:110 on a0e400c) guards with `if (_queue.IsAddingCompleted) return;` before its `try`. After `DisposeAsync` the `BlockingCollection` is disposed, and `IsAddingCompleted` itself throws `ObjectDisposedException`, so the guard meant to drop late lines throws out of the logging call instead. The `catch` right below it already treats `ObjectDisposedException` as a dropped line; the guard is just outside it.

Expected: a line logged after the node is disposed is dropped (logging does not throw; the store has stopped taking lines, as the guard intends).
Actual: `ILogger.LogWarning` throws `ObjectDisposedException` from `NodeStore.Append`, into whatever adapter or background code was logging.

Test: `NodeStoreTests.A_line_logged_after_the_node_is_disposed_is_dropped_rather_than_thrown` (tests/Bytex.Live.Tests/NodeStoreTests.cs). It starts a node with a store, stops and disposes it, then logs through a logger taken from `node.TradingRuntime.LoggerFactory`.

```text
[xUnit.net 00:00:01.17]     Bytex.Live.Tests.NodeStoreTests.A_line_logged_after_the_node_is_disposed_is_dropped_rather_than_thrown [FAIL]
  Failed Bytex.Live.Tests.NodeStoreTests.A_line_logged_after_the_node_is_disposed_is_dropped_rather_than_thrown [605 ms]
  Error Message:
   Assert.Null() Failure: Value is not null
Expected: null
Actual:   System.ObjectDisposedException: Cannot access a disposed object.
Object name: 'System.Collections.Concurrent.BlockingCollection`1[[System.String, System.Private.CoreLib, Version=10.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e]]'.
   at System.Collections.Concurrent.BlockingCollection`1.get_IsAddingCompleted()
   at Bytex.Live.Persistence.NodeStore.Append(JournalRecord record) in src/Bytex.Live/Persistence/NodeStore.cs:line 110
   at Bytex.Live.Persistence.JournalLoggerFactory.JournalLogger.Log[TState](LogLevel logLevel, EventId eventId, TState state, Exception exception, Func`3 formatter) in src/Bytex.Live/Persistence/JournalLogger.cs:line 69
   at Microsoft.Extensions.Logging.LoggerExtensions.Log(ILogger logger, LogLevel logLevel, EventId eventId, Exception exception, String message, Object[] args)
   at Microsoft.Extensions.Logging.LoggerExtensions.Log(ILogger logger, LogLevel logLevel, String message, Object[] args)
   at Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(ILogger logger, String message, Object[] args)
   at Bytex.Live.Tests.NodeStoreTests.<>c__DisplayClass10_0.<A_line_logged_after_the_node_is_disposed_is_dropped_rather_than_thrown>b__0() in tests/Bytex.Live.Tests/NodeStoreTests.cs:line 178
   at Xunit.Record.Exception(Action testCode) in /_/src/xunit.core/Record.cs:line 25
  Stack Trace:
     at Bytex.Live.Tests.NodeStoreTests.A_line_logged_after_the_node_is_disposed_is_dropped_rather_than_thrown() in tests/Bytex.Live.Tests/NodeStoreTests.cs:line 180
--- End of stack trace from previous location ---
```

### PR

## What and why

`NodeStore.Append` checked `_queue.IsAddingCompleted` before its `try`. Once the store is disposed, `BlockingCollection.IsAddingCompleted` throws `ObjectDisposedException`, so a line logged through any of a disposed node's loggers (clients are not disposed with the node and can still log) threw out of the logging call. The guard now sits inside the existing `try`, whose `catch` already counts `ObjectDisposedException` as a dropped line.

Closes #ISSUE

## Tests

`NodeStoreTests.A_line_logged_after_the_node_is_disposed_is_dropped_rather_than_thrown` fails on main with `ObjectDisposedException` from `NodeStore.Append` and passes with the fix. Full `Bytex.Live.Tests` passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## stop-cancel-token

Branch: https://github.com/Sireadell/bytex/tree/sireadell-stop-cancel-token

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-stop-cancel-token?expand=1

### Issue

TITLE: TradingNode.StopAsync with a cancelled token stops halfway when it flattens: strategies keep running and clients stay connected

With `CancelOrdersOnStop` or `ClosePositionsOnStop` set, `TradingNode.StopAsync(ct)` sends the cancels and closes, then waits two seconds for the venues to acknowledge with `await Task.Delay(TimeSpan.FromSeconds(2), ct)` (src/Bytex.Live/TradingNode.cs:896 on a0e400c). If `ct` is cancelled, already or during those two seconds (a host stopping under a shutdown deadline), the delay throws `TaskCanceledException` out of `StopAsync`. Everything after it is skipped: display quotes are not given back, state is not saved, the runtime and strategies are not stopped, neither client is disconnected, the loop is not stopped, the journal is not flushed, and `IsRunning` stays true. The strategies keep trading on a book whose orders were just cancelled.

The rest of `StopAsync` already treats the token as "stop waiting", not "stop stopping": each `DisconnectAsync(ct)` is wrapped in a catch that logs and carries on.

Expected: the stop completes without the grace period: strategies stopped, execution and data clients disconnected, `IsRunning` false.
Actual: `TaskCanceledException` from `StopAsync`, node still running.

Test: `TradingNodeTests.A_stop_whose_token_is_already_cancelled_still_stops_the_strategies_and_disconnects` (tests/Bytex.Live.Tests/TradingNodeTests.cs), `CancelOrdersOnStop = true`, `StopAsync(new CancellationToken(canceled: true))`.

```text
[xUnit.net 00:00:02.55]     Bytex.Live.Tests.TradingNodeTests.A_stop_whose_token_is_already_cancelled_still_stops_the_strategies_and_disconnects [FAIL]
  Failed Bytex.Live.Tests.TradingNodeTests.A_stop_whose_token_is_already_cancelled_still_stops_the_strategies_and_disconnects [2 s]
  Error Message:
   Assert.Null() Failure: Value is not null
Expected: null
Actual:   System.Threading.Tasks.TaskCanceledException: A task was canceled.
   at Bytex.Live.TradingNode.StopAsync(CancellationToken ct) in src/Bytex.Live/TradingNode.cs:line 896
   at Xunit.Record.ExceptionAsync(Func`1 testCode) in /_/src/xunit.core/Record.cs:line 76
  Stack Trace:
     at Bytex.Live.Tests.TradingNodeTests.A_stop_whose_token_is_already_cancelled_still_stops_the_strategies_and_disconnects() in tests/Bytex.Live.Tests/TradingNodeTests.cs:line 479
   at Bytex.Live.Tests.TradingNodeTests.A_stop_whose_token_is_already_cancelled_still_stops_the_strategies_and_disconnects() in tests/Bytex.Live.Tests/TradingNodeTests.cs:line 483
--- End of stack trace from previous location ---
```

### PR

## What and why

`TradingNode.StopAsync(ct)` waited two seconds for venues to acknowledge the shutdown cancels and closes with `Task.Delay(..., ct)`. A cancelled token made that delay throw out of `StopAsync`, which then never stopped the strategies, disconnected the clients, stopped the loop, saved state or flushed the journal, and left `IsRunning` true. The cancellation now only cuts the pause short and the stop carries on, as it already does for a `DisconnectAsync(ct)` that fails.

Closes #ISSUE

## Tests

`TradingNodeTests.A_stop_whose_token_is_already_cancelled_still_stops_the_strategies_and_disconnects` fails on main (`TaskCanceledException` from `StopAsync`) and passes with the fix. The token is cancelled before the call, so nothing depends on timing. Full `Bytex.Live.Tests` passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bitget-replace-leaves

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-replace-leaves

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-bitget-replace-leaves?expand=1

### Issue

TITLE: Bitget spot: amending a partly filled order places the filled part again

## What happens

Bitget spot has no amend, so `BitgetExecutionClient.ModifyOrderAsync` sends `POST /api/v2/spot/trade/cancel-replace-order`, which cancels the order and places a new one. The code's own summary says so ("Spot's replacement is a NEW order at the venue"), as does `docs/integrations/bitget.md`. The new order's size is the `size` field, and the client fills it with `ModifyOrder.Quantity` as it stands (`src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:845` at `a0e400c`).

`ModifyOrder.Quantity` is the order's total quantity, filled part included: `Order.ApplyUpdated` sets `LeavesQuantity = Quantity - FilledQuantity`. So once an order has partly filled, the replacement goes out at the full total and the part that already traded is put back on the book. If the replacement also fills, the account ends up with more than the strategy asked for.

#1101 is the same defect on Hyperliquid and #1064 on Binance spot. #932 (size missing from a price-only amend) is a different defect.

## Expected vs actual

A 0.01 BTC limit buy at 50000 fills 0.004. The strategy reprices it to 49000 and keeps the total at 0.01.

- Expected `size`: 0.01 - 0.004 = `0.006000`
- Actual `size`: `0.010000`, which rests 0.01 more on top of the 0.004 already bought

## Test

`BitgetExecutionClientTests.A_partly_filled_spot_order_is_replaced_with_only_what_is_left_of_it` in `tests/Bytex.Adapters.Tests/Bitget/BitgetExecutionClientTests.cs`:

```text
  Failed Bytex.Adapters.Tests.Bitget.BitgetExecutionClientTests.A_partly_filled_spot_order_is_replaced_with_only_what_is_left_of_it [251 ms]
  Error Message:
   Assert.Equal() Failure: Strings differ
              ↓ (pos 3)
Expected: "0.006000"
Actual:   "0.010000"
              ↑ (pos 3)
```

Related but different: #932 / PR #933 add the size to a price-only amend on the same cancel-replace line, so whichever merges second may need a small rebase.

### PR

## What and why

A Bitget spot amend is a `cancel-replace-order`, and the replacement is a new order sized by `size` alone. The client sent `ModifyOrder.Quantity`, which is the order's total, so a partly filled order was replaced at full size and the filled part went back on the book. The spot branch now sends only what is left: the amended total minus what the cached order has filled. If the amended total is not more than what has filled, the amend is refused with `OrderModifyRejected` and nothing is sent. The futures `modify-order` path is not changed.

Closes #ISSUE

## Tests

`BitgetExecutionClientTests.A_partly_filled_spot_order_is_replaced_with_only_what_is_left_of_it` amends a 0.01 order that has filled 0.004. Without the fix it sends `size` `0.010000` instead of `0.006000`. Full `Bytex.Adapters.Tests` passes (2046 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bitget-self-trade

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-self-trade

Open the PR from: https://github.com/BYTEX-TRADE/bytex/compare/main...Sireadell:bytex:sireadell-bitget-self-trade?expand=1

### Issue

TITLE: BitgetExecutionClient drops the second leg of a self-trade because both orders carry the same tradeId

## What happens

`BitgetExecutionClient.HandleFill` (`src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:426-438` at `a0e400c`) skips repeated fills from the private `orders` channel with `_seenTrades.Add(tradeId)` (line 432). The key is the venue's trade id alone.

A trade id names one match, and a match has two sides. Bitget's place-order sets `stpMode` to `none` unless told otherwise, and this client never sends `stpMode`. So two of the account's own orders can trade with each other, for example a strategy's resting sell and another strategy's buy on the same account. The venue then pushes one update for each order, and both carry the same `tradeId`. The first leg is booked. The second is taken for a repeat and dropped: its order gets no `OrderFilled`, stays open in the engine, and the position is out by the full trade size.

#1567 is the same defect in the Gate clients and #1705 in OKX. #2235 is the core `Position` side of self-trades, which is a different piece of code.

## Expected vs actual

A buy (venue order 1) and a sell (venue order 2), both 0.01 at 50000, match each other in trade `t-self`. Each order gets one push with `status` `filled`, `baseVolume` 0.01, `tradeId` `t-self`.

- Expected: two `OrderFilled`, one per order (buy, then sell)
- Actual: one `OrderFilled`, for the buy only

## Test

`BitgetExecutionClientTests.Both_legs_of_a_self_trade_are_booked_although_they_share_the_trade_id` in `tests/Bytex.Adapters.Tests/Bitget/BitgetExecutionClientTests.cs`:

```text
  Failed Bytex.Adapters.Tests.Bitget.BitgetExecutionClientTests.Both_legs_of_a_self_trade_are_booked_although_they_share_the_trade_id [349 ms]
  Error Message:
   Assert.Equal() Failure: Collections differ
                                                                                       ↓ (pos 1)
Expected: <generated>                                    [O-20231114-221320-001-001-1, O-20231114-221320-001-001-2]
Actual:   ListSelectIterator<OrderFilled, ClientOrderId> [O-20231114-221320-001-001-1]
```

### PR

## What and why

`BitgetExecutionClient` skipped repeated stream fills by the venue trade id alone. When two of the account's own orders match each other, both orders' pushes carry the one trade id, so the second leg was dropped and its order stayed open with no fill. The key is now the venue order id plus the trade id. A repeat of the same fill on the same order, such as the venue resending order state after a resubscribe, is still skipped.

Closes #ISSUE

## Tests

`BitgetExecutionClientTests.Both_legs_of_a_self_trade_are_booked_although_they_share_the_trade_id` sends one leg of a self-trade for each of two orders, then a later message on the same socket so the test knows both legs were read. Without the fix only the buy is filled. `The_same_fill_twice_is_booked_once` still passes. Full `Bytex.Adapters.Tests` passes (2046 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---
