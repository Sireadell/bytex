# 2 more ByteX bugs ready to post (round 20, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 21, and tests/Bytex.Live.Tests passes with each fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 21.

Posting order: node-start-ignores-loadstate, view-working-orders. Both are in Bytex.Live but touch different files and do not conflict. view-working-orders is the twin of #827 (fixed in NodeController only); name #827 as related.

---

## node-start-ignores-loadstate

Branch: https://github.com/Sireadell/bytex/tree/sireadell-node-start-ignores-loadstate

PR title: fix(live): skip saved strategy state at node start when loadState is false

### Issue

TITLE: TradingNode restores saved strategy state at start even when tradingRuntime.loadState is false

### What happens

`TradingNode.RestoreSavedState` (`src/Bytex.Live/TradingNode.cs:994`, run from `StartAsync` at line 590 whenever the store has `RestoreState` on, which is the default) loads each strategy's NodeStore checkpoint and calls `Load()`. It never checks `tradingRuntime.loadState`.

1.0.1 made the other state paths honour these flags. `CollectState` returns nothing when `saveState` is false (line 887). `NodeController.StartAsync` loads a hot-added strategy only when `LoadState` is true (`NodeController.cs:148`). `TradingRuntime.Start` calls `ModuleHost.LoadState()` only when `Config.LoadState` is true (`TradingRuntime.cs:127`). The node's own start is the one path that skips the check. So a host that sets `loadState: false` to start its strategies fresh still gets them back from the last checkpoint on disk.

### Expected vs actual

The store holds `{"phase": "2"}` for `REMEMBER-001`. The node is started with `LoadState = false`. With loading switched off, nothing should call `OnLoad`, so `Phase` should stay at its initial 0, the same result as a hot add with `LoadState = false` (`ResumptionTests` case `(true, true, false, 0)`). Actual: `Phase` is 2.

### Test

`ResumptionTests.A_node_told_not_to_load_state_starts_its_strategies_fresh`

```text
Failed Bytex.Live.Tests.ResumptionTests.A_node_told_not_to_load_state_starts_its_strategies_fresh [288 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 0
Actual:   2
```

### Related but different

#244 / #245 (the controller did not save or reload state; the fix added the `LoadState` check there, not at node start). #979 (an exception in `CollectState`).

### PR

## What and why

`TradingNode.RestoreSavedState` loaded every strategy's NodeStore checkpoint at start without checking `tradingRuntime.loadState`. `CollectState`, the controller's hot add and `TradingRuntime.Start` already follow `saveState` and `loadState`. So a node set to `loadState: false` still started its strategies from the last checkpoint. The fix still restores the clock's timer schedules (node state, saved whatever `saveState` says, the same as `SaveClock`) and skips the strategy and module states when `loadState` is false.

Closes #ISSUE

## Tests

`ResumptionTests.A_node_told_not_to_load_state_starts_its_strategies_fresh` saves a checkpoint, starts a node with `LoadState = false` and checks that the strategy starts at 0. It fails without the fix (Expected 0, Actual 2).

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

## view-working-orders

Branch: https://github.com/Sireadell/bytex/tree/sireadell-view-working-orders

PR title: fix(live): list in-flight and emulated orders in the control channel's view

### Issue

TITLE: The control channel's view leaves out a strategy's submitted and emulated orders that its strategies reply counts as working

Since 1.0.1, `NodeController` counts a strategy's working orders as every order that is not closed (`WorkingOrders`, src/Bytex.Live/Control/NodeController.cs:271-272), so an order still on its way to the venue (`Submitted`) and a stop the node holds for its trigger (`Emulated`) count, as #827 asked. The `view` a monitor draws the node from still lists each strategy's orders with `cache.OrdersOpen(strategyId: ...)` (src/Bytex.Live/Control/NodeControl.cs:366), and `OrdersOpen` only holds Accepted, Triggered, PendingUpdate, PendingCancel and PartiallyFilled (`Order.IsOpen`, src/Bytex.Core/Model/Orders/Order.cs:222).

So for the same strategy at the same moment the `strategies` reply says `openOrders: 1` while `view` shows `orders: []`, and the order's instrument is missing from `instruments` too. An operator watching the view does not see the protective stop the node is holding, or an order that is about to be live.

**Expected:** the view lists the order (status `Submitted` or `Emulated`), matching the controller's count of 1.
**Actual:** the view's `orders` is empty.

Test: `NodeControllerTests.The_view_lists_every_order_the_controller_counts_as_working` (venue answers nothing; one case submits a market order, one an emulated stop-market). Both cases fail on main:

```text
Failed Bytex.Live.Tests.NodeControllerTests.The_view_lists_every_order_the_controller_counts_as_working(emulated: False) [342 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
Failed Bytex.Live.Tests.NodeControllerTests.The_view_lists_every_order_the_controller_counts_as_working(emulated: True) [109 ms]
  Error Message:
   Assert.Single() Failure: The collection was empty
```

Related but different: #827 (remove-strategy ignored these orders; fixed in the controller only), #1870 (view leaves out reconciliation).

### PR

## What and why

`NodeControlServer.ViewPayload` listed a strategy's orders with `Cache.OrdersOpen`, which leaves out an order still on its way to the venue and a stop the node holds for its trigger. The controller's `strategies` reply counts both as working since 1.0.1, so a host saw `openOrders: 1` and an empty `orders` list for the same strategy. The view now lists every order of the strategy that is not closed, the same set the controller counts.

Closes #ISSUE

## Tests

`NodeControllerTests.The_view_lists_every_order_the_controller_counts_as_working` (submitted and emulated cases) fails without the fix and passes with it.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

