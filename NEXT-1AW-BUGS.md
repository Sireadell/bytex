# 2 more ByteX bugs ready to post (round 74, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27). No exchange keys needed.

- restart-open-loss-mark: MEDIUM-HIGH. After a restart, the first price charges a carried position's whole open loss to the new period's loss limit, so the node can stop (or flatten) on its first quote. docs/concepts/risk.md promises the opposite. Related #880, #296.
- document-node-updated-instrument: MEDIUM. Document strategies keep the instrument definition from start, so after a venue changes the tick size every order they place is denied until restart.

---

## restart-open-loss-mark

Branch: https://github.com/Sireadell/bytex/tree/sireadell-restart-open-loss-mark

### Issue

TITLE: After a restart, the first price charges what a carried open position was already down to the new period's loss limit

## What happens

`OrderPolicy.OnStart` marks each venue's period at what it has realised and what its open positions are worth (`MarkFor(venue, restored: true)`, `src/Bytex.Core/Engines/OrderPolicy.cs:386`, mark built at `:1393`). After a restart, `Cache.LoadFromDatabase` restores positions but no prices, so `Portfolio.UnrealizedPnls` skips every open position (`src/Bytex.Core/Portfolios/Portfolio.cs:181`) and the mark records 0 open PnL for them. At the first quote the position's whole loss against its entry price counts as lost in this period.

docs/concepts/risk.md:234-236: "a position that is still under water from yesterday does not spend today's limit. What the account realised before the engine started belongs to no period the engine measures." The same loss closed before the restart is excluded (`Restarted_engine_excludes_pre_start_realized_losses_only`). Left open, it stops the node.

## Expected vs actual

`MaxLossPerPeriod = 1000 USDT`, default `StopTrading`. A long of 1 BTC bought at 50,000 is in the cache, the engine starts, then a quote at 48,500 arrives (1,500 down, all of it before the start).

- Expected: stays `Active`, as it does when a 48,500 quote was cached before `Start()`. Only a further fall to 47,500 (1,000 after the start) stops it.
- Actual: `Reducing` at the first quote. With `OnLossLimit = Flatten`, the restart closes the position.

## Test

`A_restart_opens_the_period_where_a_carried_position_stands_whether_or_not_a_price_is_cached` in `tests/Bytex.Core.Tests/Engines/OrderPolicyLossWatchTests.cs`. On 1aa9c57 the `true` case passes and the `false` case fails:

```text
Failed Bytex.Core.Tests.Engines.OrderPolicyLossWatchTests.A_restart_opens_the_period_where_a_carried_position_stands_whether_or_not_a_price_is_cached(priceCachedAtStart: False) [69 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Active
Actual:   Reducing
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2
```

Related but different: #880 (realised PnL before start, fixed by the restored mark), #4753 (venues with no cached account), #296 (equity basis before balances arrive).

### PR

## What and why

Closes #ISSUE

After a restart the cache holds positions but no prices, so the period mark that `OrderPolicy.OnStart` takes leaves out what an open position is already down. At the first quote that whole loss is charged to the new period. If it reaches `MaxLossPerPeriod`, the node stops right away, and with `Flatten` it also closes the position. The same loss would be excluded if the position had been closed before the restart, or if a price had been cached at start.

`PeriodMark` now notes the positions that were open but had no price when the mark was taken. It adds each one's open PnL to the mark at that position's first price, so only what the position loses after that counts against the period. The start mark used by the `SinceStart` drawdown baseline is settled the same way. Positions opened after the mark, and marks opened flat in the engine's first period, behave as before.

## Tests

`OrderPolicyLossWatchTests.A_restart_opens_the_period_where_a_carried_position_stands_whether_or_not_a_price_is_cached`: without the fix the case with no cached price fails (`Expected: Active`, `Actual: Reducing`). Bytex.Core.Tests (2063) and Bytex.Backtest.Tests (1003) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## document-node-updated-instrument

Branch: https://github.com/Sireadell/bytex/tree/sireadell-document-node-updated-instrument

### Issue

TITLE: Document nodes keep the instrument from strategy start, so a tick change published mid-session prices orders the order policy refuses

`EvaluationPlan.Compile` (src/Bytex.Documents/Runtime/EvaluationPlan.cs:226-227) reads each node's instrument from the cache once, at `OnStart`, into `NodeBuildContext.Instrument`. `NodeBase.Instrument` (src/Bytex.Documents/Runtime/NodeBase.cs:26) then prefers that captured copy:

```csharp
protected Instrument? Instrument => Ctx.Instrument ?? Services.Cache.Instrument(Ctx.MarketKey);
```

When the venue changes the instrument later and the data client publishes it again (`RequestInstruments`/`SubscribeInstrument` -> `MarketDataService.ProcessInstrument` -> `Cache.AddInstrument`), every node keeps the old tick, lot and minimums. `act.order`, `act.bracket`, `risk.exit` and the others go on rounding prices to the old tick and turning tick offsets into old-tick amounts. The order policy checks against the cache (`OrderPolicy.cs:453`, `CheckPrice` at :881-891), so after a coarser tick every document order is denied with `PRICE_PRECISION` or `PRICE_INCREMENT` until the strategy restarts.

Reproduction (`InstrumentUpdateTests` in tests/Bytex.Documents.Tests/InstrumentUpdateTests.cs): BTCUSDT starts on a 0.01 tick. The cache then gets the same market on a 0.1 tick (precision 1), and a buy limit `act.order` fires.

- Wired price 100.07. Expected 100.1: the nearest 0.1 tick, at precision 1. Actual 100.07, at precision 2, which `CheckPrice` refuses.
- Wired price 100 with an offset of 5 ticks. Expected 100 - 5 x 0.1 = 99.5. Actual 99.95.

```text
Failed Bytex.Documents.Tests.InstrumentUpdateTests.Order_node_tick_offset_uses_the_tick_of_an_instrument_updated_after_start
  Assert.Equal() Failure: Values differ
  Expected: 99.5
  Actual:   99.95
Failed Bytex.Documents.Tests.InstrumentUpdateTests.Order_node_prices_on_the_tick_of_an_instrument_updated_after_start
  Assert.Equal() Failure: Values differ
  Expected: 100.1
  Actual:   100.07
```

This is different from #829, where the sandbox venue dropped resting orders when an instrument was published again.

Related but different: #829 (sandbox dropped resting orders on a republish), #1530 (PositionNode when Ctx.Instrument is null), #2122 (pricing a node by the instrument it trades).

### PR

## What and why

`NodeBase.Instrument` preferred the instrument captured when the evaluation plan was compiled at start over the one the cache holds. A tick, lot or minimum that the venue changes and republishes during the session never reached the document's nodes. They kept pricing and offsetting on the old tick, and the order policy, which checks the cached definition, denied their orders. The getter now reads the cache first and falls back to the captured definition only when the market is not cached.

Closes #ISSUE

## Tests

`InstrumentUpdateTests` (tests/Bytex.Documents.Tests/InstrumentUpdateTests.cs): after the cache gets BTCUSDT on a 0.1 tick, an `act.order` limit is priced at 100.1 rather than 100.07, and a 5-tick offset gives 99.5 rather than 99.95. Both tests fail without the fix. The whole Bytex.Documents.Tests project passes (637 tests).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
