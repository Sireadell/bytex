# 2 more ByteX bugs ready to post (round 33 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: flatten-account-client HIGH, inverse-daily-loss LOW-MEDIUM (may conflict with #3070's PR, same node).

---

## flatten-account-client

Branch: https://github.com/Sireadell/bytex/tree/sireadell-flatten-account-client

### Issue

TITLE: Halt, stop and loss-limit flatten send a position's close to the venue's first client, not the client of the position's account

**What happens**

A node can run two execution clients for one venue, each on its own account: `docs/integrations/binance.md` says the venue is `BINANCE` for spot, USD-M and COIN-M, and that a node using more than one market routes commands with `clientId`. The engine's own closes cannot do that. `PaperShutdown.ClosePosition` (used by `TradingNode.Halt(closePositions: true)` and `closePositionsOnStop`, `src/Bytex.Backtest/PaperShutdown.cs:75`) and `OrderPolicy.Flatten` (loss limit, `src/Bytex.Core/Engines/OrderPolicy.cs:1211`) build `SubmitOrder(..., positionId, null, null, ...)` with no client id. `OrderCoordinator.Route` (`src/Bytex.Core/Engines/OrderCoordinator.cs:794`) then uses `ClientFor(null, venue)`, which returns the venue's first registered client (`RegisterClient` uses `_routing.TryAdd`, line 134).

With a spot client registered first, a futures position's reduce-only close goes to the spot client. That client holds no such position, so the halt or loss limit leaves the futures position open.

**Expected vs actual**

The position records its account (`Position.AccountId`), and exactly one registered client trades that account on that venue. Halt and loss-limit flatten promise "every open position sent a reduce-only market order", so the close should reach that client. Actually it reaches the other account's client.

**Test**

`ShutdownHelperTests.Close_goes_to_the_client_of_the_account_that_holds_the_position` in `tests/Bytex.Live.Tests/ShutdownHelperTests.cs`: two fake clients on venue FAKE (accounts FAKE-001 and FAKE-FUTURES). The position is opened through FAKE-FUT, then flattened by ShutdownHelper (`lossLimit: false`) and by the loss limit (`lossLimit: true`).

```text
  Failed Bytex.Live.Tests.ShutdownHelperTests.Close_goes_to_the_client_of_the_account_that_holds_the_position(lossLimit: False) [199 ms]
  Error Message:
   Assert.DoesNotContain() Failure: Filter matched in collection
             ↓ (pos 0)
Collection: [SubmitOrder { CommandId = 93776a50-c8c7-477c-b047-7d0da37da0d0, CreatedTime = 2023-11-14T22:13:20.0000000Z, ModuleHostId = TRADER-001, StrategyId = Mine-001, MarketKey = bx-market:v2/FAKE/ETHUSDT, ClientId = , Order = MarketOrder(SELL 1.0000 bx-market:v2/FAKE/ETHUSDT MARKET GTC, status=Accepted, client_order_id=O-20231114-221320-001-001-1002, venue_order_id=FAKE-1, position_id=None, tags=[SHUTDOWN]), PositionId = bx-market:v2/FAKE/ETHUSDT-Mine-001, OrderScheduleId =  }]
  Stack Trace:
     at Bytex.Live.Tests.ShutdownHelperTests.Close_goes_to_the_client_of_the_account_that_holds_the_position(Boolean lossLimit) in /root/work/w-live/tests/Bytex.Live.Tests/ShutdownHelperTests.cs:line 204
  Failed Bytex.Live.Tests.ShutdownHelperTests.Close_goes_to_the_client_of_the_account_that_holds_the_position(lossLimit: True) [40 ms]
  Error Message:
   Assert.DoesNotContain() Failure: Filter matched in collection
             ↓ (pos 0)
Collection: [SubmitOrder { CommandId = b746e9ae-d7ce-4c85-b4b1-ea675ba80f23, CreatedTime = 2023-11-14T22:13:20.0000000Z, ModuleHostId = TRADER-001, StrategyId = Mine-001, MarketKey = bx-market:v2/FAKE/ETHUSDT, ClientId = , Order = MarketOrder(SELL 1.0000 bx-market:v2/FAKE/ETHUSDT MARKET GTC, status=Accepted, client_order_id=O-20231114-221320-001-001-1002, venue_order_id=FAKE-1, position_id=None, tags=[LOSS_LIMIT_FLATTEN]), PositionId = bx-market:v2/FAKE/ETHUSDT-Mine-001, OrderScheduleId =  }]
  Stack Trace:
     at Bytex.Live.Tests.ShutdownHelperTests.Close_goes_to_the_client_of_the_account_that_holds_the_position(Boolean lossLimit) in /root/work/w-live/tests/Bytex.Live.Tests/ShutdownHelperTests.cs:line 204
Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 259 ms - Bytex.Live.Tests.dll (net10.0)
```

Related but different: #2575 (cancel owed on arrival loses its named client), #1280 (OrderSchedule children lose ClientId), #1366 (emulated orders lose ClientId).

### PR

TITLE: fix(core): route an engine-built close to the client of the position's account

## What and why

Closes #ISSUE

Halt/stop flatten (`PaperShutdown.ClosePosition`) and loss-limit flatten (`OrderPolicy.Flatten`) submit closes with no client id. `OrderCoordinator.Route` sent them to the venue's first registered client. On a node with two clients for one venue on different accounts (for example Binance spot and USD-M futures), a position on the second account went to the first account's client and stayed open.

`Route` now picks a client for a `SubmitOrder` that names no client but names a position. It uses the one registered client on that venue whose `AccountId` is the position's account. An explicit client id still wins. With no position, or with zero or several clients for that account, routing is unchanged (venue route, then the default client).

## Tests

`ShutdownHelperTests.Close_goes_to_the_client_of_the_account_that_holds_the_position` (theory: ShutdownHelper flatten and loss-limit flatten) fails without the fix: the close lands on the other account's client. The test support gains an optional account id on `FakeExecutionClient` and an optional client id on `ProbeStrategy.Submit`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## inverse-daily-loss

Branch: https://github.com/Sireadell/bytex/tree/sireadell-inverse-daily-loss

### Issue

TITLE: risk.dailyLoss compares an inverse contract's BTC loss with a limit written in USD, so it never trips

## What happens

`risk.dailyLoss` with the default `unit: quote` documents its limit as "an amount in the quote currency: 100 on BTCUSDT is 100 USDT of realised loss on the day". The node reads the day's loss from `Portfolio.RealizedPnl`, which is in the settlement currency. On an inverse contract (Binance COIN-M, Bybit inverse) that is the base coin, so the BTC figure is compared with the USD number unchanged: a 100 USD limit is treated as 100 BTC and the node stays `ok` through losses of thousands of dollars.

Where: `src/Bytex.Documents/Catalog/Types/RiskNodes.cs:920-926` (`DailyLossNode.Evaluate`) on 1aa9c57. `risk.exposure` already converts an inverse position to the quote currency (#1593); this node does not.

## Expected vs actual

BTCUSD inverse perpetual, multiplier 1. Long 1,000 contracts at 50,000, closed at 40,000:
realised = 1000 x (1/50000 - 1/40000) = -0.005 BTC = -0.005 x 40,000 = -200 USD.

- `limit: 100` (USD): expected `ok = false`, actual `ok = true` (-0.005 > -100).
- `limit: 300` (USD): `ok = true` either way.

## Test

`SizingBoundaryTests.Inverse_daily_loss_limit_is_in_quote_currency` in `tests/Bytex.Documents.Tests/SizingBoundaryTests.cs`:

```text
Failed Bytex.Documents.Tests.SizingBoundaryTests.Inverse_daily_loss_limit_is_in_quote_currency(limit: 100, ok: False) [6 ms]
 Assert.Equal() Failure: Values differ
Expected: False
Actual:   True
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2
```

Related but different: #1593 (risk.exposure on inverse), #3070 (other strategies' PnL), #2996 (percentOfBalance without a balance), #749, #212.

### PR

## What and why

Closes #ISSUE

`risk.dailyLoss` with `unit: quote` compared the day's realised PnL, which is in the settlement currency, with a limit written in the quote currency. On an inverse contract the PnL is in the base coin, so a 100 USD limit acted as 100 BTC and the node never stopped trading.

For an inverse instrument and `unit: quote`, the limit is now converted to the coin at the node's current market price (`MarketPrice`), the same price the other nodes read. With no price the node reports `ok = false` rather than compare mismatched units. Linear instruments and `percentOfBalance` (already in the settlement currency) are unchanged, and `todayPnl` is still reported in the settlement currency.

## Tests

`SizingBoundaryTests.Inverse_daily_loss_limit_is_in_quote_currency`: 1,000 contracts long at 50,000, closed at 40,000, realise -0.005 BTC = -200 USD. A 100 USD limit must trip (failed on main: `Expected: False, Actual: True`), a 300 USD limit must not.

`dotnet test tests/Bytex.Documents.Tests`: Passed 637, Failed 0.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
