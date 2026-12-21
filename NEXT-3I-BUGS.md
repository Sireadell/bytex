# 3 more ByteX bugs ready to post (round 19, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. All tests fail on 1aa9c57 (checked Dec 21). gate-position-fractional is the position-report half of a fix 1.0.1 made elsewhere; #1850 is related.

---

## mit-arrival-trigger-price

Branch: https://github.com/Sireadell/bytex/tree/sireadell-mit-arrival-trigger-price

### Issue

TITLE: Simulator fills an if-touched order placed inside a bar at its trigger, not at the market, when the trigger is already reached on arrival

A `MarketIfTouched` or `LimitIfTouched` order submitted while a bar is being replayed (for example from an `OrderFilled` handler, which runs synchronously with zero latency) and whose trigger is already reached when it arrives is filled at its trigger price. The market never traded through that trigger after the order existed, so the fill is at a price nobody offered at that moment.

Where (main 1aa9c57, `src/Bytex.Backtest/OrderMatchingEngine.cs`): `SubmitOrder` calls `MatchOrder(order, aggressive: true)` (line 719). For an MIT the touch calls `FillMarket(..., triggeredAt: trigger)` (line 1086), which uses the trigger whenever `_continuousMove` is set (line 1249). `MatchTriggeredLimit` does the same for an LIT (line 1116). `_continuousMove` is true for every step after the bar's open, including the step during which the order arrived.

Repro: flat bar at 100. Buy limit 99. Next bar O 100 H 100.20 L 98 C 99. The entry fills at 99 on the way to the low of 98. On that fill, submit a buy MIT with trigger 99.50 (or a buy LIT with trigger 99.50 and limit 99.80).

- Expected: fill at 98.00. A buy if-touched order is touched when the ask is at or below its trigger. The ask is 98.00, so it fills there. A quote-driven arrival past the trigger already does this (`Market_if_touched_order_triggers_from_the_other_side_and_fills_at_the_market`).
- Actual: fill at 99.50, so the buyer pays 1.50 above the market on each unit.

Test: `BarExecutionTests.If_touched_order_placed_inside_a_bar_past_its_trigger_fills_at_the_market_not_at_the_trigger` (tests/Bytex.Backtest.Tests/BarExecutionTests.cs)

```text
  Failed ...If_touched_order_placed_inside_a_bar_past_its_trigger_fills_at_the_market_not_at_the_trigger(limit: True)
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 98.00
Actual:   99.50
  Failed ...If_touched_order_placed_inside_a_bar_past_its_trigger_fills_at_the_market_not_at_the_trigger(limit: False)
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 98.00
Actual:   99.50
```

### PR

## What and why

An if-touched order that arrives inside a bar with its trigger already reached was filled at its trigger price. `_continuousMove` assumes the price traded through the trigger, but it was crossed before the order existed. Matching on arrival now treats this as a gap and fills at the market, the same as an arrival on a quote. Held bracket legs, which are released with a venue id that was announced earlier, keep path pricing at the trigger. Resting orders are unchanged.

`OrderMatchingEngine` gets a private `_arriving` flag, set around `MatchOrder` in `SubmitOrder` and restored afterwards. `FillMarket`, `FillStopMarket` and `MatchTriggeredLimit` now read `_continuousMove && !_arriving`. No public API change.

Closes #ISSUE

## Tests

`BarExecutionTests.If_touched_order_placed_inside_a_bar_past_its_trigger_fills_at_the_market_not_at_the_trigger` covers MIT and LIT. Both cases fail without the fix (99.50 instead of 98.00). The whole `Bytex.Backtest.Tests` project passes: 1005 tests.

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

## dailyloss-strategy-scope

Branch: https://github.com/Sireadell/bytex/tree/sireadell-dailyloss-strategy-scope

### Issue

TITLE: risk.dailyLoss counts other strategies' realized PnL on the same instrument

**What happens**

`risk.dailyLoss` takes the day's realized PnL from `Services.Portfolio.RealizedPnl(Ctx.MarketKey)` (`src/Bytex.Documents/Catalog/Types/RiskNodes.cs:883` on 1aa9c57). `Portfolio.RealizedPnl` (`src/Bytex.Core/Portfolios/Portfolio.cs:248`) sums every position in the cache on that instrument, whichever strategy owns it. So when two strategies trade the same instrument:

- the other strategy's profit hides this strategy's loss, and the guard keeps letting it enter after it has passed its limit;
- the other strategy's loss trips the guard of a strategy that has not lost anything.

In 1.0.1, `act.close`, `act.order` and `act.bracket` were moved off the account-wide portfolio onto the strategy's own positions (`Cache.PositionsOpen(marketKey, strategyId)`). `risk.dailyLoss` was left on the portfolio.

**Expected vs actual** (limit 5 USDT, both positions 1 BTC opened at 100 on the same UTC day)

| This strategy closes at | Other strategy closes at | Expected `todayPnl` / `ok` | Actual |
|---|---|---|---|
| 90 (-10) | 120 (+20) | -10 / false | +10 / true |
| 101 (+1) | 80 (-20) | +1 / true | -19 / false |

Expected is this strategy's own realized PnL: (90 - 100) x 1 = -10 and (101 - 100) x 1 = +1.

**Test**

`PositionAccountingTests.Daily_loss_counts_only_this_strategys_realized_pnl` in `tests/Bytex.Documents.Tests/PositionAccountingTests.cs`.

```text
  Failed Bytex.Documents.Tests.PositionAccountingTests.Daily_loss_counts_only_this_strategys_realized_pnl(ownExit: 90, otherExit: 120, expected: -10) [122 ms]
   Assert.Equal() Failure: Values differ
Expected: -10
Actual:   10.00000000
  Failed Bytex.Documents.Tests.PositionAccountingTests.Daily_loss_counts_only_this_strategys_realized_pnl(ownExit: 101, otherExit: 80, expected: 1) [2 ms]
   Assert.Equal() Failure: Values differ
Expected: 1
Actual:   -19.00000000
Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 151 ms - Bytex.Documents.Tests.dll (net10.0)
```

### PR

## What and why

`risk.dailyLoss` read `Portfolio.RealizedPnl(marketKey)`, which sums every position on the instrument, including other strategies'. Another strategy's profit could hide this strategy's loss past its limit, and another strategy's loss could block a strategy that had not lost. The node now sums the realized PnL of this strategy's own positions on the instrument (`Cache.Positions(marketKey, strategyId)`), as `act.close`, `act.order` and `act.bracket` already do.

Closes #ISSUE

## Tests

`PositionAccountingTests.Daily_loss_counts_only_this_strategys_realized_pnl` (two cases: own loss masked by another strategy's profit, and another strategy's loss blocking this one). Both fail without the fix (`todayPnl` 10 instead of -10, -19 instead of 1) and pass with it. The full `Bytex.Documents.Tests` project passes (637 tests).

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

## gate-position-fractional

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gate-position-fractional

### Issue

TITLE: Gate futures position report floors fractional contract sizes to whole contracts

## What happens

Since 1.0.1 every derivative request, signed ones included, carries `X-Gate-Size-Decimal: 1` (`GateHttp`, GateCommon.cs:362), so `/futures/usdt/positions` answers tenths of a contract on contracts with `enable_decimal: true`. Order and fill reports read sizes with `GateFuturesVenue.MarketQuantity`, which keeps the fraction. `GeneratePositionStatusReportsAsync` still uses `GateFuturesVenue.ToQuantity` (GateFuturesExecutionClient.cs:896 on 1aa9c57), which goes through `Instrument.MakeQuantity` and floors to one whole contract (the multiplier).

So the position report disagrees with the fills that built the position, and a position smaller than one contract is reported with quantity 0 and a Long or Short side.

## Expected vs actual

From the fixture contracts: ETH_USDT `quanto_multiplier` 0.01, ARIA_USDT `quanto_multiplier` 100.

- ETH_USDT `size "4633.4"`: expected 4633.4 x 0.01 = 46.334 ETH long, actual 46.33.
- ARIA_USDT `size "-0.5"`: expected 0.5 x 100 = 50 ARIA short, actual 0 (floored to a multiple of 100).

Reconciliation compares this with the node's position (46.334 from the fills) and sees a difference that is not there.

## Test

`GateExecutionClientTests.A_position_report_keeps_a_fractional_contract_size` in tests/Bytex.Adapters.Tests/Gate/GateExecutionClientTests.cs. The stub answers decimal sizes only when the request carries the header, as the venue does; the client sends it.

```text
Failed Bytex.Adapters.Tests.Gate.GateExecutionClientTests.A_position_report_keeps_a_fractional_contract_size
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 46.334
Actual:   46.33
```

Related: #1850 (same truncation, data clients), fixed there for trades, books and candles but not here.

### PR

## What and why

`GateFuturesExecutionClient.GeneratePositionStatusReportsAsync` converted the venue's position size with `GateFuturesVenue.ToQuantity`, which floors to a whole contract. Signed derivative requests carry `X-Gate-Size-Decimal: 1` since 1.0.1, so `/positions` returns fractional contracts on `enable_decimal` contracts, and the report understated them (46.334 ETH read as 46.33; 0.5 contract of ARIA_USDT read as 0). The order and fill reports already use `GateFuturesVenue.MarketQuantity`; the position report now uses it too. Whole-contract sizes give the same value as before.

Closes #ISSUE

## Tests

`GateExecutionClientTests.A_position_report_keeps_a_fractional_contract_size`: positions of 4633.4 ETH_USDT contracts and -0.5 ARIA_USDT contracts must report 46.334 ETH long and 50 ARIA short. Without the fix it fails with `Expected: 46.334 Actual: 46.33`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

