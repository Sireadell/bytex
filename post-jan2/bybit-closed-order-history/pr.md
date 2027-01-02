## What and why

Closes #ISSUE

Since 3 December 2026 Bybit's order history leaves out Cancelled, Rejected and Deactivated orders unless `orderStatus` names them. `GenerateOrderStatusReportsAsync` never named them, so reconciliation missed every order cancelled or rejected in the window.

The history read is unchanged. When the window ends within the past 24 hours, which is as far back as the venue keeps these orders, a second read asks for `orderStatus=Cancelled,Rejected,Deactivated` and adds the orders the first read did not list. It is a separate read because naming Cancelled also drops partly filled orders from the answer.

## Tests

`BybitExecutionClientTests.Order_history_includes_the_cancelled_orders_the_venue_returns_only_when_asked`.

On main:

```text
Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
```

With the fix, the whole test project: `tests/Bytex.Adapters.Tests`: passed 2999, failed 0, skipped 5 (live). Linux, .NET 10.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
