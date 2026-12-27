# 1 more ByteX bug ready to post (round 69, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 27). Impact: MEDIUM. No exchange keys needed. Bytex.Live.Tests passes with the fix.

---

## coordinator-lookback

Branch: https://github.com/Sireadell/bytex/tree/sireadell-coordinator-lookback

### Issue

TITLE: tradingRuntime.orderCoordinator.reconciliationLookback is accepted but never read, so reconciliation still looks back one day

**What happens**

`OrderCoordinatorConfig.ReconciliationLookback` (`src/Bytex.Core/Engines/OrderCoordinator.cs:31`) is documented as "How far back reconciliation looks for fills when no cached state exists". A node configuration can set it as `tradingRuntime.orderCoordinator.reconciliationLookback`, and the strict reader (`BytexJson.Strict`) accepts it, so nothing tells the user that it does nothing. No code reads it. The start-up reconciliation in `TradingNode.ReconcileAsync` (`src/Bytex.Live/TradingNode.cs:785`) only uses `TradingNodeConfig.ReconciliationLookback`, which defaults to one day.

Impact: MEDIUM. Say a node was down for three days and its config sets `"orderCoordinator": { "reconciliationLookback": "7.00:00:00" }`. It asks each venue for only one day of history, so fills from days 2 and 3 are never reconciled and the positions it starts trading on are wrong.

(`ManageExternalOrders` on the same record isn't read anywhere either.)

**Expected vs actual**

With the coordinator lookback at 7 days and the node's own lookback left at its default, the first `GenerateMassStatusAsync` should get `since` = now - 7 days. It actually gets now - 1 day.

**Test**

`Reconciliation_honours_the_order_coordinators_lookback_when_the_node_sets_none` in `tests/Bytex.Live.Tests/TradingNodeTests.cs`. It uses the existing fake execution client that records `since`. Run on 1aa9c57:

```text
  Failed Bytex.Live.Tests.TradingNodeTests.Reconciliation_honours_the_order_coordinators_lookback_when_the_node_sets_none [126 ms]
  Error Message:
   Assert.InRange() Failure: Value not in range
Range:  (2026-12-20T08:37:50.9763753+00:00 - 2026-12-20T10:37:51.0485584+00:00)
Actual: 2026-12-26T09:37:51.0032553+00:00
```

Related but different: #5085 (range validation of the node's own lookback).

### PR

## What and why

Closes #ISSUE

`tradingRuntime.orderCoordinator.reconciliationLookback` is accepted by the strict node configuration reader and documented as how far back reconciliation looks for fills, but nothing read it. The node always reconciled from now minus its own `reconciliationLookback` (default one day).

`TradingNodeConfig` now has an internal `EffectiveReconciliationLookback`. The node's own setting still wins. When that is left at its default, the order coordinator's value is used. `ReconcileAsync` reads this value. Nothing changes for configurations that set neither, or only the node's own. No public API change.

## Tests

`TradingNodeTests.Reconciliation_honours_the_order_coordinators_lookback_when_the_node_sets_none` sets the coordinator lookback to 7 days and checks the `since` the fake execution client receives. It fails without the fix (since = now - 1 day). `Reconciliation_asks_the_venue_for_history_since_now_minus_the_configured_lookback` still passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
