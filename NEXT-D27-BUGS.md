# 1 more ByteX bugs ready to post (round D27, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: tier-account-position. It sits close to #1917 (tier crossing for one strategy, fixed on main); name #1917 as related.

---

## tier-account-position

Branch: https://github.com/Sireadell/bytex/tree/sireadell-tier-account-position

PR title: fix(core): price a tiered margin addition at the account's whole position

### Issue

TITLE: OrderPolicy prices a tiered-margin addition from its own strategy's position, so an order that lifts the account into a higher tier is forwarded with too little margin

With a `TieredMarginModel`, `OrderPolicy.AdditionalMargin` works out the tier from the position the order adds to, but only counts positions of the order's own strategy (`src/Bytex.Core/Engines/OrderPolicy.cs:804`, `PositionsOpen(marketKey: instrument.Id, strategyId: order.StrategyId)`). A venue tiers the account's position, whoever opened it; the simulated venue does the same (`SimulatedExchange.MarginRequirement` uses the account's position per market). The same method already uses the account-wide net position for its reversal branch.

Setup: 20x leverage, tiers 5% below 100,000 USDT and 10% from 100,000. Strategy OTHER-001 holds 1 BTC long at 50,000 on the account, with 2,500 posted. Strategy S-001 buys 1 BTC at 50,000.

Expected: the account's position becomes 100,000 of notional, the 10% tier, so 10,000 must be posted in all: 7,500 more. With 7,499 free the order is denied with INSUFFICIENT_MARGIN.
Actual: the policy sees no held position, prices 1 BTC alone in the 5% tier (2,500) and forwards the order with 7,499 free. The venue then refuses it, or the account sits under its tier requirement.

Related but different: #1917 (same-strategy addition at a tier change, now handled), #837 (simulated venue), #2781 (document sizing), #4057 (hedging opposite-side orders).

Test: `OrderPolicyMarginTests.Tier_crossing_counts_the_position_another_strategy_holds_on_the_account`

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyMarginTests.Tier_crossing_counts_the_position_another_strategy_holds_on_the_account(free: 7499, approved: False) [4 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: False
Actual:   True
  Stack Trace:
     at Bytex.Core.Tests.Engines.OrderPolicyMarginTests.Tier_crossing_counts_the_position_another_strategy_holds_on_the_account(Decimal free, Boolean approved) in tests/Bytex.Core.Tests/Engines/OrderPolicyMarginTests.cs:line 275
Failed!  - Failed:     1, Passed:    37, Skipped:     0, Total:    38
```

### PR

## What and why

Closes #ISSUE

`OrderPolicy.AdditionalMargin` built the tiered-margin basis from the order's own strategy's open positions. The venue tiers the account's whole position on the market, so an addition on top of another strategy's position was priced in a lower tier and forwarded with too little free margin. The basis now counts every open position on the account and market on the order's side (still filtered by account id and side), matching the reversal branch in the same method, which already uses the account-wide net position.

## Tests

- `OrderPolicyMarginTests.Tier_crossing_counts_the_position_another_strategy_holds_on_the_account` (7,499 free: denied; 7,500 free: forwarded). Fails on main at 7,499.
- `dotnet test tests/Bytex.Core.Tests -c Debug`: 2063 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

