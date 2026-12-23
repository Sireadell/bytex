# 1 more ByteX bug ready to post (round 37 of this session, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 23). Impact: MEDIUM (lower if both legs are reduce-only, since the venue then clamps the extra).

---

## ouo-resize-while-pending

Branch: https://github.com/Sireadell/bytex/tree/sireadell-ouo-resize-while-pending

### Issue

TITLE: ManageContingentOrders drops an OUO resize when the sibling is still pending its previous resize

With `StrategyConfig.ManageContingentOrders`, a partial fill of one OUO leg shrinks the other leg with `ModifyOrder(linked, linked.FilledQuantity + order.LeavesQuantity)` (`src/Bytex.Core/Trading/Strategy.cs:557` on 1aa9c57). `ModifyOrder` returns without sending anything when the order is `PendingUpdate` (`Strategy.cs:343`), and every live execution client emits `OrderPendingUpdate` as soon as it sends an amend. So when a second fill on the first leg arrives before the venue confirms the first resize, that resize is skipped, and nothing checks again when the sibling's `OrderUpdated` arrives (`ManageContingencies` only runs on fill/cancel/expire/reject/deny, `Strategy.cs:203`).

Example: OUO exits A and B, 1.000 each.
- A fills 0.400, B is amended to 0.600 and goes `PendingUpdate`.
- A fills 0.300 more: A has 1.000 - 0.700 = 0.300 left, so B may only exit 0.300.
- B's amend lands at 0.600. No further amend is sent.

Expected: B is resized to 0.300 once its pending amend lands.
Actual: B stays working at 0.600. If both legs fill, the exits sell 0.700 + 0.600 = 1.300 against a 1.000 position, opening a 0.300 position the other way.

Test: `StrategyContingencyTests.Ouo_fill_during_a_pending_resize_shrinks_the_sibling_once_the_resize_lands` in `tests/Bytex.Core.Tests/Trading/StrategyContingencyTests.cs`. On 1aa9c57:

```text
  Failed Bytex.Core.Tests.Trading.StrategyContingencyTests.Ouo_fill_during_a_pending_resize_shrinks_the_sibling_once_the_resize_lands [196 ms]
   Assert.Equal() Failure: Values differ
Expected: 0.300
Actual:   0.600
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 215 ms - Bytex.Core.Tests.dll (net10.0)
```

Related but different: #232 (rejected/denied legs and the resize formula). This report is about a resize that never gets sent at all.

### PR

## What and why

Closes #ISSUE

With `ManageContingentOrders`, an OUO partial fill shrinks the sibling with `ModifyOrder`, which refuses an order that is `PendingUpdate`. A second fill that arrives while the first resize is still pending was dropped, so the sibling kept more quantity than the remaining position. If both legs then filled, the exits went past the position.

`ManageContingencies` now also runs on `OrderUpdated` for OUO orders: once the amend has landed, the order is checked against each open sibling that has fills, and shrunk to `FilledQuantity + sibling.LeavesQuantity` if it still has more left than the sibling. This only applies when the sibling has fills, so OUO legs of different sizes with no fills are not changed, and it stops on its own once both legs have the same quantity left. `OrderModifyRejected` is left out on purpose so that a venue that keeps rejecting the amend cannot cause a loop of amends.

## Tests

`StrategyContingencyTests.Ouo_fill_during_a_pending_resize_shrinks_the_sibling_once_the_resize_lands` fails without the fix (expected 0.300, actual 0.600). The test fake gained `EmitPendingUpdate` and `EmitUpdated`. `Bytex.Core.Tests` (2062) and `Bytex.Backtest.Tests` (1003) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
