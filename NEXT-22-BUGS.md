# 2 more ByteX bugs ready to post (round 22, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 21, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 21.

Posting order: reset-module-timers, binance-stp-decrement. binance-stp-decrement follows #557/#558 (STP reports as canceled) for the surviving order; name both as related. Held, branches pushed but do not post: cancel-held-exit (the cancel twin of Sireadell's own #2679/#2680, may be grouped with it), databento-shared-sequence (trade ids repeat within one venue message; real but no engine path drops them today, evidence is Databento's docs).

---

## reset-module-timers

Branch: https://github.com/Sireadell/bytex/tree/sireadell-reset-module-timers

PR title: fix(core): cancel a runtime module's timers when it is reset

### Issue

TITLE: RuntimeModule.Reset leaves the previous run's timers and alerts on the clock

After `Stop()` and `Reset()`, a runtime module's timers and time alerts from its previous run stay registered on the clock. After `Start()` they fire into the new run, even if the new run never set them.

`src/Bytex.Core/Trading/RuntimeModule.cs:112-126` on `1aa9c57`: `ResetOwnedState` releases streams, pending requests, startup responses and indicators, but not `_ownedTimers`. `DisposeOwnedState` (lines 159-169) does cancel them (the #1783 fix), and `Strategy.ResetOwnedState` (`Strategy.cs:446-455`) cancels its own GTD alerts on reset. Plain `SetTimer`/`SetTimeAlert` registrations are left out.

Expected vs actual: a module sets a 1 s timer `pulse` and an alert `exit` at T0+5s, then Stop, Reset, Start. The new run set no timers, so advancing to T0+5s should deliver nothing and leave the clock empty. Instead the module gets 5 `pulse` events and the `exit` alert, and `Probe-001:pulse` stays on the clock.

Test: `RuntimeModuleTests.Reset_cancels_the_timers_the_module_set_in_its_previous_run`

```text
[xUnit.net 00:00:00.51]     Bytex.Core.Tests.Trading.RuntimeModuleTests.Reset_cancels_the_timers_the_module_set_in_its_previous_run [FAIL]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: ["OnTimeEvent", "OnEvent", "OnTimeEvent", "OnEvent", "OnTimeEvent", ···]
  Stack Trace:
     at Bytex.Core.Tests.Trading.RuntimeModuleTests.Reset_cancels_the_timers_the_module_set_in_its_previous_run() in tests/Bytex.Core.Tests/Trading/RuntimeModuleTests.cs:line 567
```

Related but different: #1783 / #1785 (the same timers on Dispose, now fixed), #1265 (MarketDataService snapshot and aggregator timers on Stop/Reset/Dispose), #1418 (indicators on reset).

### PR

## What and why

`RuntimeModule.ResetOwnedState` now cancels the timers and alerts the module set, the same way `DisposeOwnedState` already does. Before this, a module that was stopped, reset and started again got timer events and alerts from its previous run. The cancel loop is moved into one private helper that both paths use. No public API change.

Closes #ISSUE

## Tests

- `RuntimeModuleTests.Reset_cancels_the_timers_the_module_set_in_its_previous_run` fails on main and passes with the fix.
- `tests/Bytex.Core.Tests`: 2062 passed, 0 failed. Also green: Bytex.Backtest.Tests 1003, Bytex.Documents.Tests 635, Bytex.Live.Tests 428 (+10 skipped).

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

## binance-stp-decrement

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-stp-decrement

PR title: fix(binance): keep a decremented self-trade order working on spot

### Issue

TITLE: Binance spot: a TRADE_PREVENTION report for an order that stays on the book (STP DECREMENT/TRANSFER) is reported as canceled

### What happens

`BinanceExecutionClient.HandleExecutionReport` turns every spot `executionReport` with `x: "TRADE_PREVENTION"` into `OrderCanceled`, whatever its status `X` (`src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:417-419` on main). The `EXPIRED` case right below it looks at the status; this one does not.

Under STP modes `DECREMENT` and `TRANSFER`, Binance adds the prevented quantity to both orders and expires only the smaller one ([STP FAQ](https://developers.binance.com/docs/binance-spot-api-docs/faqs/stp_faq), Scenario G: maker of 6 against a DECREMENT taker of 2 ends `status: NEW`, `preventedQuantity: 2`). The FAQ also gives the rule: while an order is open, `origQty - executedQty - preventedQuantity` is what can still fill. So the surviving order gets a `TRADE_PREVENTION` report with `X: NEW` (or `PARTIALLY_FILLED`) and keeps working at the venue, while the engine marks it canceled. Its later fills arrive for an order the engine thinks is closed.

### Expected vs actual

Order of 1 BTC, report `x: TRADE_PREVENTION, X: NEW, q: 1, z: 0, A: 0.4`.
- Expected: the order stays open with quantity 1 - 0.4 = 0.6 (`OrderUpdated`).
- Actual: `OrderCanceled`.

#557 / #558 (slx202) added the `TRADE_PREVENTION` case for `X: EXPIRED_IN_MATCH`; that case is still correct and still covered by `Stopping_a_self_trade_cancels_the_prevented_leg`. This report is about the status that is not terminal.

### Test

`tests/Bytex.Adapters.Tests/Binance/BinanceRecordedTests.cs`, `A_decremented_self_trade_keeps_the_order_working_with_less_quantity`

```text
Failed Bytex.Adapters.Tests.Binance.BinanceRecordedTests.A_decremented_self_trade_keeps_the_order_working_with_less_quantity [73 ms]
  Error Message:
   Assert.IsType() Failure: Value is not the exact type
Expected: typeof(Bytex.Core.Model.Events.OrderUpdated)
Actual:   typeof(Bytex.Core.Model.Events.OrderCanceled)
```

### PR

## What and why

Closes #ISSUE

A spot `TRADE_PREVENTION` report with status `NEW` or `PARTIALLY_FILLED` comes from STP `DECREMENT`/`TRANSFER`: the venue removed the prevented quantity, but the order is still on the book. `HandleExecutionReport` now reports that as `OrderUpdated` with quantity `q - A` (original quantity less the cumulative prevented quantity), and keeps `OrderCanceled` for every other `TRADE_PREVENTION` status (`EXPIRED_IN_MATCH`, as before).

## Tests

- `BinanceRecordedTests.A_decremented_self_trade_keeps_the_order_working_with_less_quantity` fails without the fix (`OrderCanceled` instead of `OrderUpdated`).
- `Stopping_a_self_trade_cancels_the_prevented_leg` still passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

