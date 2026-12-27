# 1 more ByteX bug ready to post (round 70, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 27). Impact: LOW. No exchange keys needed. Core, Backtest and Documents tests pass with the fix.

---

## gtc-expire-time

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gtc-expire-time

### Issue

TITLE: A GTC order built with an expire time expires in a backtest, while live venues keep it working

`OrderFactory.Limit`, `StopMarket`, `StopLimit`, `MarketIfTouched`, `LimitIfTouched`, the trailing stops and `MarketToLimit` keep `expireTime` on the order whatever the time in force (`src/Bytex.Core/Trading/OrderFactory.cs:188` and the methods after it). `BracketOrder` in the same file drops it unless the order is GTD (`OrderFactory.cs:255`).

The rest of the engine reads that field two ways:

- Live: Binance sends `goodTillDate` only for GTD (`BinanceExecutionClient.cs:766`), Kraken and KuCoin read the expiry only in their GTD branch, and the strategy's GTD timers skip non-GTD orders (`Strategy.cs:481`). A GTC order with an expire time never expires.
- Simulated: `OrderMatchingEngine.ExpireIfDue` (`OrderMatchingEngine.cs:993`), `SimulatedExchange` (`SimulatedExchange.cs:968`) and the emulator (`OrderCoordinator.cs:673`) expire on `ExpireTime` alone.

So `OrderFactory.Limit(..., TimeInForce.Gtc, expireTime)` expires at that time in a backtest or paper run, and the same order keeps working live. The backtest drops the fills the live strategy would get.

Expected (docs/concepts/orders.md, "Time in force": only `Gtd` takes an `expireTime`): a GTC buy limit at 99.50, given expire time 2500 ms, stays working and fills on the 3000 ms quote at 99.30/99.40.
Actual: it expires at 2500 ms and never fills.

Tests: `TimeInForceTests.Gtc_order_given_an_expire_time_keeps_working_past_it` (tests/Bytex.Backtest.Tests/TimeInForceTests.cs) and `OrderFactoryTests.An_expire_time_is_kept_only_on_gtd_orders_as_on_a_bracket` (tests/Bytex.Core.Tests/Trading/OrderFactoryTests.cs).

```text
Failed Bytex.Backtest.Tests.TimeInForceTests.Gtc_order_given_an_expire_time_keeps_working_past_it
  Assert.Equal() Failure: Strings differ
                                         ↓ (pos 31)
Expected: "Initialized,Submitted,Accepted,Filled"
Actual:   "Initialized,Submitted,Accepted,Expired"

Failed Bytex.Core.Tests.Trading.OrderFactoryTests.An_expire_time_is_kept_only_on_gtd_orders_as_on_a_bracket
  Assert.All() Failure: 3 out of 3 items in the collection did not pass.
    Error: Assert.Null() Failure: Value of type 'Nullable<UnixNanos>' has a value
           Expected: null
           Actual:   2024-01-01T00:01:00.0000000Z
```

Related but different: #3495 (GTD expiry timing), #4340 (emulated DAY order), #788 (GTD report without an expire time).

### PR

## What and why

`OrderFactory` now keeps an expire time only on GTD orders, as `BracketOrder` already does. Before this change, a GTC or Day order built with an expire time expired at that time on the simulated venue and in the emulator. Live venues and the strategy's GTD timers ignore that time, so the backtest and live runs differed.

Closes #ISSUE

## Tests

- `TimeInForceTests.Gtc_order_given_an_expire_time_keeps_working_past_it`: a GTC limit given an expire time keeps working past it and fills on a later crossing quote.
- `OrderFactoryTests.An_expire_time_is_kept_only_on_gtd_orders_as_on_a_bracket`: only the GTD order keeps its expire time. GTC limit, GTC stop-market and Day market-to-limit orders do not.

Both fail without the fix. Bytex.Core.Tests (2062), Bytex.Backtest.Tests (1004) and Bytex.Documents.Tests (635) all pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

