# 4 more ByteX bugs ready to post (round 21, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 21, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 21.

Posting order: quote-sized-max-position, bybit-order-history-week, information-bars-source-bars, liquidation-exit-reason. quote-sized-max-position edits OrderPolicy.TrimToMaxPosition, which Sireadell's #2770 and slx202's #2894 also change, so it may need a small rebase after either merges. bybit-order-history-week is the order-history twin of #1938 (fills, fixed in 1.0.1); name #1938 and #1942 as related.

---

## quote-sized-max-position

Branch: https://github.com/Sireadell/bytex/tree/sireadell-quote-sized-max-position

PR title: fix(core): hold quote-quantity orders to MaxPositionBase

### Issue

TITLE: OrderPolicy lets a quote-quantity order open past MaxPositionBase

`RiskLimits.MaxPositionBase` says an order that would add past the base-asset cap is denied. `OrderPolicy.TrimToMaxPosition` returns early for every quote-quantity order (`src/Bytex.Core/Engines/OrderPolicy.cs:1478`, `|| order.IsQuoteQuantity ||`), so a buy sized in quote currency is never held to the cap at all, however large.

Example: BTCUSDT spot, `MaxPositionBase = { BTCUSDT: 0.001 }`, no BTC held, 10,000 USDT free. A quote-quantity limit buy of 1,000 USDT at 50,000.00 buys 1,000 / 50,000 = 0.02 BTC, twenty times the cap. The same buy written as 0.02 BTC is denied with `MAX_POSITION`; the quote-sized one is forwarded.

Expected: denied with `MAX_POSITION`, judged at the base size it buys (quote / (multiplier x price), as the margin check in `CheckOrder` already converts it).
Actual: forwarded.

Test: `OrderPolicyLimitsTests.A_quote_sized_order_above_max_position_is_denied` (plus `A_quote_sized_order_inside_max_position_is_sent`, which passes before and after).

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyLimitsTests.A_quote_sized_order_above_max_position_is_denied [46 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [SubmitOrder { CommandId = c6f0415d-bc99-4c5a-8237-584674567c77, CreatedTime = 2024-01-01T00:00:00.0000000Z, ModuleHostId = TESTER-001, StrategyId = S-001, MarketKey = bx-market:v2/BINANCE/BTCUSDT, ClientId = , Order = LimitOrder(BUY 1000 bx-market:v2/BINANCE/BTCUSDT LIMIT GTC @ 50000.00, status=Initialized, client_order_id=O-1, venue_order_id=None, position_id=None, tags=[]), PositionId = , OrderScheduleId =  }]
  Stack Trace:
     at Bytex.Core.Tests.Engines.OrderPolicyLimitsTests.AssertDenied(RiskHarness h, String code) in tests/Bytex.Core.Tests/Engines/OrderPolicyLimitsTests.cs:line 52
   at Bytex.Core.Tests.Engines.OrderPolicyLimitsTests.A_quote_sized_order_above_max_position_is_denied() in tests/Bytex.Core.Tests/Engines/OrderPolicyLimitsTests.cs:line 313
```

Related but different: #2769 (a reversing order past the cap on the other side), #2893 (same-side orders in one list), #2861 (ModifyOrder growth), #2863 (reduce-only flag alone), #179 (WouldReduce quote units), #89 (modify quote amends).

### PR

## What and why

`TrimToMaxPosition` skipped every quote-quantity order, so a buy sized in quote currency could open a position of any size past `MaxPositionBase`. It now converts the quote amount to base at the order's reference price (quote / (multiplier x price), inverse: quote / multiplier), the same conversion the margin check uses, and holds that size to the cap. With no usable price it denies with `MAX_POSITION`, since the size cannot be judged. The two `MAX_POSITION` messages touched are now written with `CultureInfo.InvariantCulture`.

Closes #ISSUE

## Tests

- `OrderPolicyLimitsTests.A_quote_sized_order_above_max_position_is_denied` fails without the fix (the order is forwarded).
- `OrderPolicyLimitsTests.A_quote_sized_order_inside_max_position_is_sent` pins that a quote-sized buy exactly at the cap still goes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (no public change)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (none)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

---

## bybit-order-history-week

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bybit-order-history-week

PR title: fix(bybit): read order history a week at a time when the period is longer

### Issue

TITLE: Bybit order status reports for a period longer than seven days miss newer orders or fail

`BybitExecutionClient.GenerateOrderStatusReportsAsync(..., openOnly: false)` sends the whole period as one `startTime`/`endTime` pair to `GET /v5/order/history` (src/Bytex.Adapters.Bybit/BybitExecutionClient.cs:659-663 on main 1aa9c57).

Bybit's docs for Get Order History (`startTime` parameter): "Only startTime is passed, return range between startTime and startTime+7 days ... If both are passed, the rule is endTime - startTime <= 7 days".

So for a period longer than a week:

- start only: the venue answers for the first week after `start`, and every newer order is missing.
- start and end: the request breaks the documented rule and the read fails.

1.0.1 fixed the same rule for fills (#1938): `GenerateFillReportsAsync` now reads `/v5/execution/list` a week at a time. The order history read on the same endpoint family did not get that change. (#1942 is the OKX version of this. #1940 is the single-order lookup and is a different bug.)

**Expected:** every order in the period is reported, as fills are.
**Actual:** see the output below. The stub venue holds one order from 9 days ago and one from 1 hour ago. The query starts 10 days back.

Test: `BybitRecordedTests.Order_history_reaching_back_more_than_seven_days_returns_the_newest_orders`

```text
Failed ...Order_history_reaching_back_more_than_seven_days_returns_the_newest_orders(explicitEnd: True)
  Error Message:
   Bytex.Adapters.Bybit.BybitApiException : Bybit error 10001: The time range cannot exceed 7 days
Failed ...Order_history_reaching_back_more_than_seven_days_returns_the_newest_orders(explicitEnd: False)
  Error Message:
   Assert.Equal() Failure: Collections differ
                                                  ↓ (pos 1)
Expected: <generated>                     ["old", "recent"]
Actual:   OrderedIterator<string, string> ["old"]
```

### PR

## What and why

`/v5/order/history` takes at most seven days per request, the same rule as `/v5/execution/list`. Fill reports already read a week at a time (#1938). Order reports still sent the whole period in one request. This PR makes the weekly-window reader that fills use take a path, and uses it for the order history read. The open-order snapshot (`openOnly: true`) is unchanged and still has no window.

Closes #ISSUE

## Tests

`BybitRecordedTests.Order_history_reaching_back_more_than_seven_days_returns_the_newest_orders` (with and without an explicit end) uses a stub venue that enforces the documented window. It fails on main and passes with the fix. The existing `The_order_history_window_is_distinct_from_the_open_order_snapshot` still passes. Bytex.Adapters.Tests: 2511 passed, 5 skipped, 0 failed.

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

## information-bars-source-bars

Branch: https://github.com/Sireadell/bytex/tree/sireadell-information-bars-source-bars

PR title: fix(core): count finer bars toward imbalance and runs thresholds

### Issue

TITLE: Imbalance and runs bar aggregators never close a bar from source bars: HandleBar adds no flow

On 1aa9c57, `ImbalanceBarAggregator` and `RunsBarAggregator` take bars through the public `HandleBar`, but nothing they receive that way is ever measured. `InformationBarAggregator` only overrides `ApplyUpdate` (src/Bytex.Core/Engines/InformationBars.cs:68-86), so a bar goes to the base `BarAggregator.HandleBarCore` (src/Bytex.Core/Engines/SamplingMethod.cs:210-214). That folds the bar into the open OHLCV and calls an empty `AfterUpdate`. It is not signed, its flow is not added, and `Crossed()` is never checked. Any number of source bars produce no bar. The next trade then closes one bar that holds all of them.

1.0.1 fixed this for tick, volume and value aggregators (`HandleBarCore` overrides, covered by `Source_bars_preserve_ohlc_and_split_across_thresholds`), but not for the information-bar twin.

Example: two 1-minute bars, closes 100.00 then 101.00, volume 3 each. A bar has no aggressor, so the class's own rule applies: the first update is a buy by convention, and the second rises, so it is a buy too. Tick flow is 1 + 1 = 2, volume 3 + 3 = 6, value 300 + 303 = 603. So `tickimbalance/2`, `volumeruns/5` and `valueimbalance/600` should each emit one bar (O 99, H 102, L 98, C 101, V 6) on the second bar. Each emits none.

Test: `InformationBarTests.Source_bars_count_toward_the_threshold_and_close_a_bar` (3 cases).

```text
Failed Bytex.Core.Tests.Engines.InformationBarTests.Source_bars_count_toward_the_threshold_and_close_a_bar(method: TickImbalance, step: 2, expected: 1) [< 1 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 1
Actual:   0
Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3
```

(VolumeRuns/5 and ValueImbalance/600 fail the same way.)

Related but different: #1290 (signed price in value flow, reset order), #2023 (mismatched rules accepted), #284 (TimeBarAggregator.Stop state).

### PR

## What and why

`InformationBarAggregator` now overrides `HandleBarCore`. It treats a source bar as one update: it signs the bar's close by the tick rule (a bar has no aggressor), counts its whole volume (or volume times |close| for value) at that close, and checks the threshold, the same as for a tick. The bar is never split, which matches the class's own "an update is never split" rule. The sign, flow and threshold logic moved into a private `Measure` that both paths share. No public API changes.

Closes #ISSUE

## Tests

`InformationBarTests.Source_bars_count_toward_the_threshold_and_close_a_bar` (TickImbalance, VolumeRuns and ValueImbalance) fails on main (0 bars) and passes with the fix.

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

## liquidation-exit-reason

Branch: https://github.com/Sireadell/bytex/tree/sireadell-liquidation-exit-reason

PR title: fix(backtest): report a venue liquidation as the position's exit reason

### Issue

TITLE: A position the simulated venue liquidates is reported with exit reason "market"

**What happens**

1.0.1 added `PositionReportRow.ExitReason` (positions.csv, the tearsheet's Reason column, report JSON). A margin position the simulated venue force-closes shows `market` there, the same as a position the strategy closed itself with a market order.

`SimulatedExchange` tags its own closing order with `SimulatedExchange.LiquidationTag` (`"LIQUIDATION"`, src/Bytex.Backtest/SimulatedExchange.cs:173, used at :713). Its doc says the tag is there "so a report can tell it from the account's own". `ExitReasonOf` (src/Bytex.Backtest/Results.cs:696-716) checks the `SHUTDOWN` tag and `exit:` tags but not this one. So it falls through to the order type, and a reduce-only market order reads as `market`.

**Expected vs actual**

The closing order is reduce-only, carries `LIQUIDATION` and is the position's `ClosingOrderId`. The tag gives the reason, as `SHUTDOWN` gives `shutdown` for a terminal Paper close. Expected `liquidation`. Actual `market`.

**Test**

`LiquidationTests.The_position_report_names_a_liquidation_as_its_exit`: one contract long at 50,000 on a thin 20x account, price falls to 47,400, venue liquidates (the setup of the existing `The_closing_order_is_the_venues_own_and_says_so`). It then reads the closed row from `GetResult().Positions`.

```text
Failed Bytex.Backtest.Tests.LiquidationTests.The_position_report_names_a_liquidation_as_its_exit [269 ms]
  Error Message:
   Assert.Equal() Failure: Strings differ
           ↓ (pos 0)
Expected: "liquidation"
Actual:   "market"
           ↑ (pos 0)
```

Related but different: #2790 (terminal close with latency), #2667 (liquidation order ids), #531 (duplicate liquidations).

### PR

## What and why

`PositionReportRow.ExitReason` now reports `liquidation` when the position's closing order is the venue's own reduce-only close tagged `SimulatedExchange.LiquidationTag`. Before, it fell through to the order type and showed `market`, so a liquidated trade could not be told apart from a strategy's own market exit in positions.csv or the tearsheet.

Closes #ISSUE

## Tests

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it: `LiquidationTests.The_position_report_names_a_liquidation_as_its_exit` fails on main with `Expected: "liquidation" Actual: "market"`.
- [x] `dotnet build` is clean and `dotnet test` passes locally (tests/Bytex.Backtest.Tests: 1004 passed)
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/` (not applicable: no new member; one more value for an existing string field)
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md` (none)

🤖 Generated with [Claude Code](https://claude.com/claude-code)

