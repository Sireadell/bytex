# 7 more ByteX bugs ready to post (round 13 drafts)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main a0e400c. Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on main on Dec 18.

Posting order: plugin-native-dll, modulehost-dispose-isolation, cancel-on-arrival-pending, cancel-on-arrival-client, bybit-option-trades, kraken-futures-flat-position, control-command-order. The two cancel-on-arrival fixes edit the same file but merge cleanly. kraken-futures-flat-position repeats the pattern of Sireadell's own #988 (Bybit). control-command-order's test catches a thread race that failed every run but is ordering, not a test clock.

---

## plugin-native-dll

Branch: https://github.com/Sireadell/bytex/tree/sireadell-plugin-native-dll

### Issue

TITLE: PluginLoader.LoadFromDirectory fails on a plugin folder that holds a native library, so no plugin loads

`PluginLoader.LoadFromDirectory` (src/Bytex.Core/Plugins/Plugins.cs:370-392 on a0e400c) passes every `*.dll` in each plugin subfolder, and in the top folder, to `LoadFromAssembly`, which calls `AssemblyLoadContext.LoadFromAssemblyPath` (line 398). A plugin published for one runtime (`dotnet publish -r win-x64`) puts its native libraries next to its own assembly, for example `e_sqlite3.dll`. The first native library throws `BadImageFormatException`. Nothing is caught, so `--plugins` and `TradingNodeConfig.PluginDirectory` load no plugins at all.

`PluginLoadContext` already overrides `LoadUnmanagedDll` (line 439) to resolve a plugin's native dependencies, and docs/design/0006-plugin-contract.md describes a plugin folder as "one assembly + its dependencies". So a native library in the folder is expected. It is a dependency, not an assembly to search for plugins.

**Expected:** native libraries are skipped, and the managed plugin in the same folder is loaded.
**Actual:** `BadImageFormatException` is thrown and no plugin is returned.

Test: `PluginRegistryTests.A_native_library_in_a_plugin_directory_is_not_loaded_as_a_plugin_assembly` in tests/Bytex.Core.Tests/Plugins/PluginRegistryTests.cs. It copies the test assembly, which holds `SamplePlugin`, into `<tmp>/sample/` beside a 64-byte `e_sqlite3.dll` that starts with `MZ`, then calls `LoadFromDirectory`.

```text
[xUnit.net 00:00:00.71]     Bytex.Core.Tests.Plugins.PluginRegistryTests.A_native_library_in_a_plugin_directory_is_not_loaded_as_a_plugin_assembly [FAIL]
  Error Message:
   System.BadImageFormatException : Bad IL format. The format of the file '/tmp/bytex-plugins-be9f191a63584cd6a1c77c3903ec0fab/sample/e_sqlite3.dll' is invalid.
   at System.Runtime.Loader.AssemblyLoadContext.LoadFromAssemblyPath(String assemblyPath)
   at Bytex.Core.Plugins.PluginLoader.LoadFromAssembly(String assemblyPath) in src/Bytex.Core/Plugins/Plugins.cs:line 398
   at Bytex.Core.Plugins.PluginLoader.LoadFromDirectory(String directory) in src/Bytex.Core/Plugins/Plugins.cs:line 383
```

### PR

## What and why

`PluginLoader.LoadFromDirectory` loaded every `*.dll` in a plugin folder as a managed assembly. A plugin published for one runtime keeps its native libraries next to its assembly. The first native library threw `BadImageFormatException`, so no plugin in the directory loaded. The load context already resolves native dependencies through `LoadUnmanagedDll`.

The directory scan now skips files that are not assemblies. It checks each file with `AssemblyName.GetAssemblyName`, which reads only the metadata and loads nothing. `LoadFromAssembly` with an explicit path is unchanged.

Closes #ISSUE

## Tests

- `PluginRegistryTests.A_native_library_in_a_plugin_directory_is_not_loaded_as_a_plugin_assembly` fails without the fix (`BadImageFormatException`) and passes with it.
- `dotnet test tests/Bytex.Core.Tests`: 1745 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally (Bytex.Core and Bytex.Core.Tests)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## modulehost-dispose-isolation

Branch: https://github.com/Sireadell/bytex/tree/sireadell-modulehost-dispose-isolation

### Issue

TITLE: ModuleHost.Dispose stops at the first runtime module that throws, leaving the rest undisposed and the host stuck in Disposing

`ModuleHost.OnStart` and `OnStop` (src/Bytex.Core/Trading/ModuleHost.cs:255-289 on a0e400c) wrap each module in a try/catch and log `failed to start` / `failed to stop`, so one broken module does not affect the others. `OnDispose` (lines 303-314) has no such guard and calls `runtimeModule.Dispose()` directly (line 307).

When one module's `OnDispose` throws:
- every module after it in the reverse order is never disposed, so its bus subscriptions stay registered;
- `_runtimeModules`, `_strategies` and `_orderSchedules` are not cleared;
- the host stays in `Disposing`, so a second `Dispose()` throws `InvalidStateTransitionException: cannot dispose from state Disposing`;
- `TradingRuntime.Dispose` (TradingRuntime.cs:204) throws at `ModuleHost.Dispose()`, before it disposes `OrderCoordinator`, `OrderPolicy`, `MarketDataService`, `Portfolio` and the clock.

docs/extending.md says: "A component that throws is isolated rather than fatal."

**Expected:** the other modules are disposed, the host ends `Disposed` and is empty, and the failure is logged, as for start and stop.
**Actual:** the exception escapes at the broken module and nothing after it is disposed.

Test: `ModuleHostTests.Component_that_fails_to_dispose_does_not_keep_the_others_from_being_disposed` in tests/Bytex.Core.Tests/Trading/ModuleHostTests.cs. Modules Fine-001 and Broken-001 (`ThrowIn = "OnDispose"`) plus strategy S-001 are started, then the host is disposed. The reverse order is S-001, Broken-001, Fine-001.

```text
Failed Bytex.Core.Tests.Trading.ModuleHostTests.Component_that_fails_to_dispose_does_not_keep_the_others_from_being_disposed [64 ms]
  Error Message:
   Assert.Null() Failure: Value is not null
Expected: null
Actual:   System.InvalidOperationException: OnDispose failed
   at Bytex.Core.Tests.Support.ProbeRuntimeModule.OnDispose() in tests/Bytex.Core.Tests/Support/Probes.cs:line 116
   at Bytex.Core.Common.Component.Dispose() in src/Bytex.Core/Common/Component.cs:line 174
   at Bytex.Core.Trading.ModuleHost.OnDispose() in src/Bytex.Core/Trading/ModuleHost.cs:line 307
```

### PR

## What and why

`ModuleHost.OnDispose` disposed its runtime modules without the try/catch that `OnStart` and `OnStop` use. If one module threw from `OnDispose`:

- the modules after it were never disposed;
- the host stayed in `Disposing` with its lists still full;
- `TradingRuntime.Dispose` stopped there, so the engines and the clock were never disposed.

Each module's `Dispose` is now wrapped and a failure is logged (`failed to dispose`), the same way a start or stop failure is.

Closes #ISSUE

## Tests

- `ModuleHostTests.Component_that_fails_to_dispose_does_not_keep_the_others_from_being_disposed` fails without the fix (the `OnDispose` exception escapes and Fine-001 is not disposed) and passes with it.
- `dotnet test tests/Bytex.Core.Tests`: 1745 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally (Bytex.Core and Bytex.Core.Tests)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## cancel-on-arrival-pending

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cancel-on-arrival-pending

### Issue

TITLE: A cancel refused while the order is PendingCancel and not yet accepted is never sent again, so the order stays live

When a strategy cancels an order that the venue has not acknowledged yet, the venue can refuse the cancel ("unknown order"). `OrderCoordinator` is meant to remember that and send the cancel again when `OrderAccepted` arrives. It only does so when the order is `!IsOpen && !IsClosed` (`src/Bytex.Core/Engines/OrderCoordinator.cs:745`).

Binance, Bybit, Bitget and KuCoin emit `OrderPendingCancel` before asking the venue. That moves a `Submitted` order to `PendingCancel`, and `Order.IsOpen` counts `PendingCancel` as open (`src/Bytex.Core/Model/Orders/Order.cs:194`). When the refusal arrives the check fails, the retry is never armed, and the order rests at the venue after its owner cancelled it.

This is not #1275: there the flag is cleared by `OrderSubmitted`. Here the order is already `Submitted` when the cancel is sent, the flag is still set, and the `PendingCancel` status alone defeats the check. The fix in #1276 does not change it.

Steps: submit, `OrderSubmitted`, `CancelOrder`, `OrderPendingCancel`, `OrderCancelRejected`, `OrderAccepted("V-100")`.

Expected: a second `CancelOrder`, naming `V-100`, is sent on arrival. That is what happens today when the client sends no `OrderPendingCancel` (same test without that one event passes).
Actual: only the first `CancelOrder` is ever sent.

Test: `OrderCoordinatorOrderEventTests.A_cancel_refused_while_pending_before_the_venue_acknowledged_the_order_is_sent_again_on_arrival` in `tests/Bytex.Core.Tests/Engines/OrderCoordinatorOrderEventTests.cs`.

```text
Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
```

### PR

## What and why

Closes #ISSUE

`OrderCoordinator` sends a refused cancel again when its order arrives, but only for an order that is neither open nor closed. Clients that emit `OrderPendingCancel` before cancelling (Binance, Bybit, Bitget, KuCoin) move a not-yet-accepted order to `PendingCancel`, which `Order.IsOpen` counts as open, so the retry was never armed and the cancelled order stayed live at the venue.

The check now asks whether the venue has acknowledged the order: a local, `Submitted` or `PendingCancel` order with no acceptance time and nothing filled. An order that was accepted and then put in `PendingCancel` still does not qualify.

## Tests

- New: `OrderCoordinatorOrderEventTests.A_cancel_refused_while_pending_before_the_venue_acknowledged_the_order_is_sent_again_on_arrival`. On main it fails with `Expected: 2, Actual: 1` (no second `CancelOrder`).
- `dotnet test tests/Bytex.Core.Tests`: 1745 passed, 0 failed.
- `dotnet test tests/Bytex.Cli.Tests --filter "PublicSurfaceTests|TestSuiteAuditTests"`: 27 passed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## cancel-on-arrival-client

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cancel-on-arrival-client

### Issue

TITLE: OrderCoordinator sends the cancel owed on arrival to the venue's routed client instead of the client the cancel named

When a cancel reaches the venue before its order, the venue refuses it, `OrderCoordinator` remembers the order in `_cancelOnArrival`, and sends the cancel again once `OrderAccepted` arrives. That second `CancelOrder` is built with a `null` client id (`src/Bytex.Core/Engines/OrderCoordinator.cs:755` on a0e400c), so `Route` falls back to venue routing (`ClientFor`, line 193).

With two execution clients on one venue (two accounts: `BINANCE` holding the venue routing and `BINANCE-ALT`), an order submitted and cancelled through `BINANCE-ALT` has its owed cancel sent to `BINANCE`, which never held the order. The order stays working on `BINANCE-ALT` although its owner cancelled it.

Expected: the owed cancel goes through the client the owner's cancel was routed through (`BINANCE-ALT`), as the original cancel did (line 394-395 routes it with `command.ClientId`). Actual: it goes to `BINANCE`.

Test: `OrderCoordinatorRoutingTests.Cancel_sent_again_on_arrival_goes_to_the_client_the_owner_named` in `tests/Bytex.Core.Tests/Engines/OrderCoordinatorRoutingTests.cs`. It submits and cancels `O-1` through `BINANCE-ALT`, feeds `OrderSubmitted`, `OrderCancelRejected`, then `OrderAccepted`, and expects both cancels on `BINANCE-ALT` and none on `BINANCE`.

```text
  Failed Bytex.Core.Tests.Engines.OrderCoordinatorRoutingTests.Cancel_sent_again_on_arrival_goes_to_the_client_the_owner_named [98 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [CancelOrder { ..., MarketKey = bx-market:v2/BINANCE/BTCUSDT, ClientId = , ClientOrderId = O-1, VenueOrderId = V-1 }]
```

### PR

## What and why

`OrderCoordinator` sends a cancel again when an order is accepted after the venue refused its cancel for not holding it yet. That owed cancel was built with no client id, so it went to whichever client holds the venue routing. With two clients on one venue it reached the account that never held the order, and the order kept working. The coordinator now remembers the client each routed cancel was sent through and sends the owed cancel through the same one; the entry is dropped when the cancel is re-sent or the order closes.

Closes #ISSUE

## Tests

`OrderCoordinatorRoutingTests.Cancel_sent_again_on_arrival_goes_to_the_client_the_owner_named` submits and cancels an order through a second client on the same venue, then feeds `OrderCancelRejected` and `OrderAccepted`. Without the fix the owed cancel lands on the venue's routed client (`Assert.Empty() Failure: Collection was not empty`, a `CancelOrder` with `ClientId = `). Full `Bytex.Core.Tests` passes (1745 tests).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bybit-option-trades

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bybit-option-trades

### Issue

TITLE: BybitDataClient publishes trades for every loaded option on a coin when one option's trades are subscribed

**What happens**

On the option family, `SubscribeTradeTicks` subscribes `publicTrade.<underlying>` (for example `publicTrade.BTC`), because that topic is the only one that delivers option trades and it carries every contract on the coin. The client already keeps the subscribed contracts in `_optionTradeSubscribers` (src/Bytex.Adapters.Bybit/BybitDataClient.cs:31), but `HandleTrades` (BybitDataClient.cs:393-406) publishes a `TradeTick` for every row whose contract is loaded. It never checks that set.

So one subscription to `BTC-25JUN27-106000-C-USDT` publishes ticks for every BTC option the provider loaded (the repo measured 730 BTC contracts). Also, after `UnsubscribeTradeTicks` for one option while another option on the same coin stays subscribed, the unsubscribed option keeps publishing ticks.

**Expected vs actual**

Both contracts are loaded and only the call is subscribed. A `publicTrade.BTC` message has a put row followed by a call row.
- Expected: only the call's trade is published. The put was never subscribed, so the client's own subscriber set excludes it.
- Actual: the put's trade is published first, then the call's.

**Test**

`BybitInverseAndOptionTests.An_option_trade_subscription_publishes_only_the_subscribed_contracts_trades` in tests/Bytex.Adapters.Tests/Bybit/BybitInverseAndOptionTests.cs

```text
  Failed Bytex.Adapters.Tests.Bybit.BybitInverseAndOptionTests.An_option_trade_subscription_publishes_only_the_subscribed_contracts_trades [7 ms]
   Assert.Equal() Failure: Values differ
Expected: bx-market:v2/BYBIT/BTC-25JUN27-106000-C-USDT
Actual:   bx-market:v2/BYBIT/BTC-25JUN27-106000-P-USDT
```

### PR

## What and why

On the Bybit option family, one trade subscription uses the underlying's topic (`publicTrade.BTC`), which carries every contract on that coin. `HandleTrades` published a tick for every loaded contract on it. That meant ticks for options nobody subscribed to, and ticks that kept coming for an option after it was unsubscribed while another option on the same coin stayed subscribed. Now `HandleTrades` skips an option row unless its contract is in the client's existing `_optionTradeSubscribers` set. Linear, inverse and spot are unchanged.

Closes #ISSUE

## Tests

- `BybitInverseAndOptionTests.An_option_trade_subscription_publishes_only_the_subscribed_contracts_trades`: subscribes the call only and sends a `publicTrade.BTC` message with a put row followed by a call row. It fails without the fix because the put's tick is published first.
- The existing option trade tests still pass, including `Unsubscribing_one_option_leaves_the_trades_of_the_others_on_the_same_underlying`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## kraken-futures-flat-position

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-futures-flat-position

### Issue

TITLE: KrakenFuturesExecutionClient never reports a position closed at the venue, so reconciliation keeps it open

`GeneratePositionStatusReportsAsync` (src/Bytex.Adapters.Kraken/KrakenFuturesExecutionClient.cs:874-909 on a0e400c) reports only the rows of `/derivatives/api/v3/openpositions`. That endpoint lists **open** positions only: a contract the account is flat on has no row at all (it does not appear with `size: 0`), so the `size == 0m ? PositionSide.Flat` branch can never fire.

`OrderCoordinator.ReconcileMassStatus` reconciles only the positions in `PositionReports`. So if a long on `PF_XBTUSD` is closed at the venue while the node is down (stop hit, liquidation, closed by hand), the mass status after restart carries no report for `PF_XBTUSD`, and the node keeps the long it no longer has. It then sizes and manages risk against that position.

Expected: when the venue lists nothing for a contract that this account still holds open in the cache, report it `Flat` with quantity 0. The engine's own rule (`ReconcilePositionReport`: venue quantity minus cached quantity) then closes it. Actual: no report, nothing reconciled.

Test: `KrakenExecutionClientTests.A_position_the_venue_no_longer_lists_is_reported_flat` (tests/Bytex.Adapters.Tests/Kraken/KrakenExecutionClientTests.cs). It holds a 0.0006 long on `PF_XBTUSD` in the cache, serves `{"openPositions":[]}`, and expects one flat report.

```text
  Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.A_position_the_venue_no_longer_lists_is_reported_flat [271 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
```

Same defect class as #988 (Bybit), but on Kraken the venue drops the row entirely, so the adapter has to add the flat report itself.

### PR

## What and why

Kraken futures' `openpositions` lists open positions only, so a position closed at the venue while the node was down is missing from the answer rather than reported at size zero. Reconciliation acts only on reported positions, so the node kept a position the account no longer held.

`GeneratePositionStatusReportsAsync` now also reports `Flat` (quantity 0) for every position this account still holds open in the cache that the venue did not list, filtered by the requested market key. Positions of other accounts on the same venue (the spot client shares `KRAKEN`) are left alone.

Closes #ISSUE

## Tests

`KrakenExecutionClientTests.A_position_the_venue_no_longer_lists_is_reported_flat`: holds a 0.0006 long on `PF_XBTUSD` in the cache, serves an empty `openPositions`, and expects one flat report. It fails without the fix (`Assert.Single() Failure: The collection was empty`).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## control-command-order

Branch: https://github.com/Sireadell/bytex/tree/sireadell-control-command-order

### Issue

TITLE: Control channel runs strategy commands out of order: a start-strategy sent right after add-strategy is refused

The control channel is one ordered line stream, but `NodeControlServer` hands each strategy command (`strategies`, `add-strategy`, `start-strategy`, `stop-strategy`, `remove-strategy`) to its own `Task.Run` in `Answer` (src/Bytex.Live/Control/NodeControl.cs:789-807 on a0e400c). The commands then race each other.

`add-strategy` first reads the path off the loop (`NodeController.AddFromPathAsync`, `Task.Run(() => read(path))`) and only then registers the strategy. A `start-strategy` sent straight after it goes to the loop at once, finds no strategy and is refused. The host sent "add X, start X" in that order and ends with X added but stopped, plus a refusal saying "This node has no strategy called X". The same race exists between any two strategy commands, for example stop-strategy then remove-strategy.

Expected: commands are carried out, and answered, in the order the host sent them, so the first answer is the add's (done, X Ready) and the second is the start's (done, X Running).
Actual: the first answer is the start's refusal.

Test: `NodeControlStrategyTests.A_start_sent_right_after_an_add_is_carried_out_after_the_add` (tests/Bytex.Live.Tests/NodeControlStrategyTests.cs). The strategy reader is held until the node has answered a `status` sent after the start, so the start has arrived while the add is still reading. Nothing is timed.

```text
  Failed Bytex.Live.Tests.NodeControlStrategyTests.A_start_sent_right_after_an_add_is_carried_out_after_the_add [303 ms]
  Error Message:
   first answer, to the add: {"done":false,"refused":"This node has no strategy called Ema-001.","strategies":[]}
```

### PR

## What and why

`NodeControlServer.Answer` started every strategy command on its own `Task.Run`, so commands sent one after another raced. A `start-strategy` sent right after an `add-strategy` ran while the add was still reading its file, and was refused because the strategy did not exist yet.

The strategy commands now go through one chain: each waits for the one before it, so they are carried out and answered in the order they arrived. Status, halt, limits and the other commands are unchanged.

Closes #ISSUE

## Tests

`NodeControlStrategyTests.A_start_sent_right_after_an_add_is_carried_out_after_the_add` fails without the fix (the first answer is the start's refusal) and passes with it. The whole `Bytex.Live.Tests` project passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

