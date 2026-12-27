# 1 more ByteX bug ready to post (round 76, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 27). Impact: MEDIUM. No exchange keys needed.

---

## topped-up-position-avg

Branch: https://github.com/Sireadell/bytex/tree/sireadell-topped-up-position-avg

### Issue

TITLE: Reconciliation tops up a held position at the venue's whole-position average, so the node's entry price ends up between its own and the venue's

When the venue reports a bigger position than the node holds, `OrderCoordinator.ReconcilePositionReport` books the difference as a fill priced at the report's `AvgPxOpen` (`src/Bytex.Core/Engines/OrderCoordinator.cs:1571` and `:1607` on 1aa9c57). That average is the venue's entry price for its whole position, not for the part the node was missing. The node's position then averages its own cost with the venue's figure and matches neither, and every later unrealized and realized P&L figure is off. docs/concepts/live.md (Reconciliation, step 4) says the booked difference leaves the position "with the venue's average price behind it".

Example: the node holds 1.000 BTCUSDT long at 50,000 (claimed by the strategy, netting). The venue reports 1.500 long at an average of 51,000.

- Expected: the venue's cost is 1.5 x 51,000 = 76,500. The node already carries 50,000 of it, so the missing 0.5 cost 26,500 (53,000 a unit). The position ends at 1.500 @ 51,000, as the venue reports.
- Actual: the 0.5 is booked at 51,000, so the position ends at (50,000 + 25,500) / 1.5 = 50,333.33.

A missed fill on an order known to the node is already priced at the residual of the cumulative cost (`ReconcileOrderReport`, test `Missing_execution_price_is_the_residual_of_the_cumulative_cost`). The position path does not use the residual. This is a different bug from #4221, which is about rounding the average to a tick, and from #108, which is about reductions.

Test: `A_position_topped_up_by_reconciliation_ends_at_the_venues_average_price` in `tests/Bytex.Core.Tests/Engines/OrderCoordinatorReconciliationTests.cs`.

```text
Failed Bytex.Core.Tests.Engines.OrderCoordinatorReconciliationTests.A_position_topped_up_by_reconciliation_ends_at_the_venues_average_price [91 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Tuple (1.500, 51000)
Actual:   Tuple (1.500, 50333.333333333333333333333333)
```

Related but different: #4221 / #4222 (a position-only report's average rounded to a tick), #471 (missed order fills priced during reconciliation), #108 (reductions opening counter-positions), #5100 (negative venue average).

### PR

## What and why

Closes #ISSUE

`ReconcilePositionReport` booked the extra quantity a venue reports at the report's `AvgPxOpen`. That average covers the venue's whole position, so a position the node already partly held came out at a blend of the node's cost and the venue's. New exposure is now priced at the residual: the venue's total cost minus the cost of the same-side positions the node already holds, divided by the missing quantity. This is the same residual `ReconcileOrderReport` already uses for a missed fill. With no position held, the residual equals the venue's average, so adoption from flat does not change. If the residual is not positive, or the venue sent no average and the quote/trade fallback is used, the price stays as it was. Reductions are not changed.

## Tests

`OrderCoordinatorReconciliationTests.A_position_topped_up_by_reconciliation_ends_at_the_venues_average_price`: the node holds 1.000 @ 50,000 and the venue reports 1.500 @ 51,000. The position must end at 51,000, with the top-up filled at 53,000. Without the fix it ends at 50,333.33. All of `Bytex.Core.Tests` passes (2,062).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
