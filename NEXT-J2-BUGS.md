# 2 more ByteX bugs ready to post (round J2b, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Jan 2, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Jan 2.

Base: upstream main 3019939 (Engine 1.0.2). Posting order: restored-market-hold, history-live-bar-stamp. restored-market-hold: name #5982 as related (made these orders restorable but not their hold). history-live-bar-stamp: the fix for Sireadell's own #5818 only works when both bar copies share one stamp; name #5818/#5819 as related.

---

## restored-market-hold

Branch: https://github.com/Sireadell/bytex/tree/sireadell-restored-market-hold

PR title: fix(backtest): hold a restored market remainder at its last fill price

### Issue

TITLE: SimulatedExchange restores a market order still working at the bar participation cap with no balance hold, so another order can spend that money

A market order that the bar participation cap (`BarVolumeShare`) has only part-filled keeps working, and the venue holds balance for what is left. Since #5982 such an order is restored from a durable checkpoint (the sandbox's `CaptureDurableState`/`RestoreDurableState`). The restored order holds nothing, though.

`SimulatedExchange.RestoreOrder` (src/Bytex.Backtest/SimulatedExchange.cs:411) calls `Reserve(order, order.LeavesQuantity, ...)`. A market order has no price or trigger, so `Requirement` (line 1458) falls back to `engine.BestAsk ?? engine.LastPrice`. A fresh venue has no market data yet, so `Requirement` returns null and no hold is taken. The hold only comes back at the order's next fill (line 1283). Until then the balance shows as free.

Example: a cash account with 350 USDT. A market buy of 3 at a 10% share of a 10-lot bar at 100 fills 1 (100 + 0.2 fee). It then holds 2 x 100 + 0.4 fee = 200.40 USDT, leaving 49.40 free.
- Without a restart, a limit buy of 1 at 99 (needs about 99.2) is rejected, and the market order fills its last 2 lots on the next bars.
- After restore the hold is 0, so the same limit is accepted. The market order still fills, and the account ends with 49.40 USDT while a 99.198 USDT hold stays on it.

Expected: the restored remainder holds what it held before (200.40 USDT), here at its last fill price.

Test: `BatchTwoRecoveryTests.RestoredMarketRemainderKeepsItsBalanceHoldBeforeTheNextPrice`

```text
Assert.Equal() Failure: Values differ
Expected: 200.40000000
Actual:   0
```
With the hold assertion skipped, the consequence shows:
```text
Expected: Tuple (Filled, Rejected)
Actual:   Tuple (Filled, Accepted)
```

Related but different: #5982 (restored market remainder keeps its participation cap, no hold), #1749 (restored orders reserve only the remaining quantity), #2681 (engine account not published after restored holds), #4764 (closed orders restored and locking funds), #6959 (restored cash exit pair shares one hold).

### PR

## What and why

`SimulatedExchange.RestoreOrder` priced a restored order's hold from the market. A fresh venue has no market yet, so a market order still working at the bar participation cap held no balance until its next fill, and another order could spend that money. Such an order now holds at the price it last filled at, which is the price its hold was based on before the restart. Orders with a price or trigger are unchanged.

Closes #ISSUE

## Tests

- `BatchTwoRecoveryTests.RestoredMarketRemainderKeepsItsBalanceHoldBeforeTheNextPrice` fails without the fix: the hold is 0 instead of 200.40, and a later limit buy is accepted where an uninterrupted run rejects it.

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

## history-live-bar-stamp

Branch: https://github.com/Sireadell/bytex/tree/sireadell-history-live-bar-stamp

PR title: fix(core): match late history bars to live ones without the arrival stamp

### Issue

TITLE: A late bar history reply still feeds the live candle to bar indicators a second time, because the live and history copies carry different CreatedTime

**What happens**

The 1.0.2 fix for #5818 keeps a window per candle series and counts how often each bar was seen live and in history (`UpdateBarIndicators`, src/Bytex.Core/Trading/RuntimeModule.cs:427-438 on 3019939; `DeliverHistory` line 451). The bars are matched by full `Bar` record equality, which includes `CreatedTime`. The adapters stamp the two copies of one candle differently. A live candle gets the time it arrived, for example `Clock.Timestamp` in BinanceDataClient.cs:510 and BybitDataClient.cs:492. The same candle read from history gets its close time (BinanceHistory.cs:108, BybitHistory.cs:110). So when the reply comes in after the live candle, the reply's copy never matches the live one, and the indicator takes it again.

**Example**

This is the #5818 case: a 1-minute indicator, the 00:02 candle arrives live 250 ms after its close, then a reply of 00:01, 00:02 and 00:03 comes in, then 00:04 arrives live.

Expected: 00:02, 00:03, 00:04, which is 3 updates. 00:01 is older than the window and is skipped, and 00:02 was already taken.
Actual: 4 updates. 00:02 goes in twice, so an SMA or EMA right after start runs on a duplicated bar.

The #5818 test passes only because it uses the same CreatedTime for both copies.

Related but different: #5818 (the original rewind/duplicate), #2940 (reply after reset or a repeated reply), #6989 (an indicator registered after the series is already flowing).

**Test**

`BatchTwoLifecycleTests.LateHistoryDoesNotRecountALiveCandleStampedWhenItArrived` (tests/Bytex.Core.Tests/Engines/BatchTwoLifecycleTests.cs)

```text
  Failed Bytex.Core.Tests.Engines.BatchTwoLifecycleTests.LateHistoryDoesNotRecountALiveCandleStampedWhenItArrived [100 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 3
Actual:   4
```

### PR

## What and why

Closes #ISSUE.

The window that keeps a late history reply from counting a candle twice (#5818) matched bars by full record equality, `CreatedTime` included. Live candles are stamped when they arrive and history candles at their close, so the live candle in a reply never matched and went into the bar indicators a second time. Bars are now matched with `CreatedTime` left out. Everything else on the bar (series, OHLCV, event time, revision flag) still has to agree, so identical siblings of a volume split keep counting as they did. Private change, no public API change.

## Tests

- `BatchTwoLifecycleTests.LateHistoryDoesNotRecountALiveCandleStampedWhenItArrived`: fails without the fix (4 updates instead of 3), passes with it.
- `Bytex.Core.Tests`: 2212 passed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

