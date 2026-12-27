# 2 more ByteX bugs ready to post (round D27j, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: lit-take-profit-post-only, opening-equity-unpriced-holding. lit-take-profit-post-only: name newgodev's #4737/#4738 as related (they cover the market and market-if-touched legs only, and #4738 keeps post-only on limit-if-touched on purpose; this shows why that leg also loses its fill); rebase if #4738 merges first. opening-equity-unpriced-holding: name #2139 as related (its fix only values holdings that already have a rate when the mark is taken; this is the start-of-run case it missed).

---

## lit-take-profit-post-only

Branch: https://github.com/Sireadell/bytex/tree/sireadell-lit-take-profit-post-only

PR title: fix(core): do not make a bracket's limit-if-touched take-profit post-only

### Issue

TITLE: A bracket with a limit-if-touched take-profit cancels the target when the price reaches it (takeProfitPostOnly default)

`OrderFactory.BracketOrder` defaults `takeProfitPostOnly` to `true` and passes it to every take-profit type (src/Bytex.Core/Trading/OrderFactory.cs:240, :280). For `takeProfitType: OrderType.LimitIfTouched` the target is built with its limit at its own trigger (`LimitIfTouchedOrder.Create(tpParams, takeProfitPrice, takeProfitPrice, ...)`, :284).

A sell LIT at 110 triggers when the bid reaches 110 (default trigger reads the side it sells into, OrderMatchingEngine.cs TriggerReference). At that moment a sell limit at 110 is at or through the bid, so it is marketable. Being post-only, the simulated venue cancels it (OrderMatchingEngine.cs:1183 via MatchTriggeredLimit :1113). The take-profit never fills; the position stays open with only the stop.

Expected: long 1 from 100.1, bid moves to 110.5, the 110 target fills and the position closes (same as `takeProfitType: Limit`, or as LIT with `takeProfitPostOnly: false`).
Actual: target `Canceled`, position open.

Test: `ContingentOrderTests.A_limit_if_touched_take_profit_fills_when_its_price_is_reached` (tests/Bytex.Backtest.Tests).

```text
Failed Bytex.Backtest.Tests.ContingentOrderTests.A_limit_if_touched_take_profit_fills_when_its_price_is_reached [265 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Canceled
```

Related but different: #4737/#4738 (post-only on Market and MarketIfTouched legs; #4738 deliberately keeps post-only on LimitIfTouched, the case here), #293 (post-only enforced at trigger time, which is why this target is cancelled), #3258 (zero trailing offset on the bracket stop), #3365.

### PR

## What and why

Closes #ISSUE

`BracketOrder` makes the take-profit post-only by default whatever its type. A limit-if-touched target rests its limit at its own trigger, so it is marketable the moment it is touched and post-only cancels it at the price it was placed to take. The flag now applies to the take-profit unless it is a limit-if-touched order; a plain limit target keeps it.

## Tests

- Added `ContingentOrderTests.A_limit_if_touched_take_profit_fills_when_its_price_is_reached`: fails on main (target Canceled), passes with the fix.
- `dotnet test tests/Bytex.Backtest.Tests -c Debug`: 1004 passed.
- `dotnet test tests/Bytex.Core.Tests -c Debug --filter OrderFactory|VenueParity|Contingency`: 57 passed.

## Checklist

- [x] One change, test first, deterministic (simulated harness clock)
- [x] No new public API
- [x] Whole test project green

(Check .github/pull_request_template.md wording before posting.)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## opening-equity-unpriced-holding

Branch: https://github.com/Sireadell/bytex/tree/sireadell-opening-equity-unpriced-holding

PR title: fix(core): value a spot holding in the period's opening equity once it is priced

### Issue

TITLE: OrderPolicy leaves a spot holding out of the opening equity when the node starts before its first price, so percentage loss and drawdown limits use the cash balance alone

`OrderPolicy.OnStart` (src/Bytex.Core/Engines/OrderPolicy.cs:375-387) takes the first period mark with `MarkFor(venue, restored: true)`. In a backtest it always runs before any market data: `BacktestEngine` calls `InitializeAccount()` and then `TradingRuntime.Start()`, so the account is in the cache and no price is. `PeriodMark.Observe` (OrderPolicy.cs:1447-1461) then calls `AccountEquity` (OrderPolicy.cs:1400-1418). For a cash account, `Cache.ExchangeRate(BTC, USDT)` returns null, so the BTC is skipped. `Observe` never revisits a currency it has already recorded, so that figure is the basis for the whole first period. It is also the `SinceStart` drawdown basis for the whole run, because `_start` keeps that mark. #2139's fix values holdings when a price exists. Its test moves the clock to day 2 first, so this start path is never tested.

Example: 10,000 USDT + 1 BTC, `MaxLossPerPeriod` = 2% of equity, BTC first priced at 90,000 after start.
- Expected: equity 10,000 + 1 x 90,000 = 100,000, so the limit is 2,000, and a fall to 89,500 (a 500 loss) leaves the node Active.
- Actual: equity 10,000, so the limit is 200, and the node goes to Reducing.

Test: `OrderPolicyLossWatchTests.Opening_equity_counts_spot_holdings_priced_after_the_node_started`

```text
[xUnit.net 00:00:00.78]     Bytex.Core.Tests.Engines.OrderPolicyLossWatchTests.Opening_equity_counts_spot_holdings_priced_after_the_node_started [FAIL]
  Failed Bytex.Core.Tests.Engines.OrderPolicyLossWatchTests.Opening_equity_counts_spot_holdings_priced_after_the_node_started [14 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Active
Actual:   Reducing
```

Related but different: #2139 (holdings valued at all, next-day mark), #296/#297 (account or currency arriving after the mark, not its price), #4223 (non-positive prices masking ExchangeRate legs), #5832 (restart charges a carried position's loss).

### PR

## What and why

`PeriodMark` now remembers each cash holding that had no exchange rate when the period's opening equity was recorded. It adds the holding, at the amount the period opened with, the first time `Cache.ExchangeRate` can price it. Before this change, a node that started before its first price (every backtest) left base-asset holdings out of the opening equity. Percentage `MaxLossPerPeriod`, `MaxExposure` and `MaxDrawdown` were then measured against the quote cash alone: for the first period, and for the whole run with `SinceStart`. Margin accounts and already-priced holdings are unchanged. Only private members were added.

Closes #ISSUE

## Tests

`OrderPolicyLossWatchTests.Opening_equity_counts_spot_holdings_priced_after_the_node_started` fails on main (Expected Active, Actual Reducing) and passes with the fix. Bytex.Core.Tests: 2062 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

