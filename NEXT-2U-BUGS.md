# 2 more ByteX bugs ready to post (round 35 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: cancel-all-account-client HIGH, venue-account-follows-routing MEDIUM-HIGH.

Family note: with flatten-account-client (NEXT-2S) and contingency-cancel-client (NEXT-1T), these are four reports about a node with two clients on one venue. Each is a different command or check, but maintainers may group them. All four touch OrderCoordinator near Route, so later merges need small rebases. In cancel-all-account-client's issue, replace 'the engine-built position close (separate report)' with flatten-account-client's issue number once it is posted.

---

## cancel-all-account-client

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cancel-all-account-client

### Issue

TITLE: Stop, halt and loss-limit cancel-all go to the venue's first client, so a second account's orders stay working

**What happens**

A node can run two execution clients for one venue, each on its own account: `docs/integrations/binance.md` says spot, USD-M and COIN-M are all venue `BINANCE` and that a node using more than one market routes with `clientId`. The engine's own cancel-alls name no client. `PaperShutdown.Flatten` (used by `cancelOrdersOnStop` and `TradingNode.Halt(cancelOrders: true)`, `src/Bytex.Backtest/PaperShutdown.cs:38`) and the loss-limit `OrderPolicy.Flatten` (`src/Bytex.Core/Engines/OrderPolicy.cs:1189`) send `CancelAllOrders(..., clientId: null, ...)`. `OrderCoordinator.HandleCancelAll` (`src/Bytex.Core/Engines/OrderCoordinator.cs:545`) routes it with `ClientFor(null, venue)`, which is the venue's first registered client (`RegisterClient` uses `_routing.TryAdd`, line 134).

With the spot client registered first, the cancel-all for `BTCUSDT-PERP` reaches the spot client. `BinanceExecutionClient.CancelAllOrdersAsync` (`src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:902`) strips `-PERP` and sends `DELETE /api/v3/openOrders?symbol=BTCUSDT`. That cancels spot BTCUSDT orders on the other account and leaves the futures orders working after the stop, halt or loss limit.

**Expected vs actual**

Every order records its account (`Order.AccountId`), and one registered client trades that account on that venue. The cancel-all should go to that client. Actually it goes to the other account's client.

**Test**

`ShutdownHelperTests.Cancel_all_goes_to_the_client_of_the_account_the_orders_work_on` in `tests/Bytex.Live.Tests/ShutdownHelperTests.cs`. Two fake clients on venue FAKE (accounts FAKE-001 and FAKE-FUTURES). A resting limit order is placed through FAKE-FUT. Then the orders are cancelled by ShutdownHelper (`lossLimit: false`) and by the loss limit (`lossLimit: true`).

```text
  Failed Bytex.Live.Tests.ShutdownHelperTests.Cancel_all_goes_to_the_client_of_the_account_the_orders_work_on(lossLimit: True) [210 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [CancelAllOrders { CommandId = b0f9805d-4f7d-461f-ab67-7e99d6424bce, CreatedTime = 2023-11-14T22:13:20.0000000Z, ModuleHostId = TRADER-001, StrategyId = Mine-001, MarketKey = bx-market:v2/FAKE/ETHUSDT, ClientId = , OrderSide =  }]
     at Bytex.Live.Tests.ShutdownHelperTests.Cancel_all_goes_to_the_client_of_the_account_the_orders_work_on(Boolean lossLimit) in /root/work/w-live/tests/Bytex.Live.Tests/ShutdownHelperTests.cs:line 153
  Failed Bytex.Live.Tests.ShutdownHelperTests.Cancel_all_goes_to_the_client_of_the_account_the_orders_work_on(lossLimit: False) [19 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [CancelAllOrders { CommandId = fa9bbd75-183b-403f-8274-fa21b70654fa, CreatedTime = 2023-11-14T22:13:20.0000000Z, ModuleHostId = TRADER-001, StrategyId = Mine-001, MarketKey = bx-market:v2/FAKE/ETHUSDT, ClientId = , OrderSide =  }]
     at Bytex.Live.Tests.ShutdownHelperTests.Cancel_all_goes_to_the_client_of_the_account_the_orders_work_on(Boolean lossLimit) in /root/work/w-live/tests/Bytex.Live.Tests/ShutdownHelperTests.cs:line 153
Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 246 ms - Bytex.Live.Tests.dll (net10.0)
```

Related but different: the engine-built position close has the same routing gap (separate report), #3006 (Binance cancel-all reaches other strategies' orders on one symbol), #3597 (recovery-only flatten order), #1280 and #1366 (child and emulated orders lose `ClientId`).

### PR

TITLE: fix(core): route a cancel-all with no client to the client of its orders' account

## What and why

Closes #ISSUE

The cancel-alls a stop, a halt (`PaperShutdown.Flatten`) and a loss limit (`OrderPolicy.Flatten`) send name no client. `OrderCoordinator.HandleCancelAll` sent them to the venue's first registered client. On a node with two clients for one venue on different accounts (Binance spot and USD-M futures), that client cancelled the symbol on its own account, and the other account's orders stayed working.

`HandleCancelAll` now routes a cancel-all with no client id to the one registered client on that venue for each account its open orders work on. An explicit client id still wins. When no order has an account, or no single client serves the account, routing is unchanged (venue route, then the default client).

## Tests

`ShutdownHelperTests.Cancel_all_goes_to_the_client_of_the_account_the_orders_work_on` (theory: ShutdownHelper cancel and loss-limit flatten) fails without the fix: the cancel-all lands on the other account's client. The test support gets an optional account id on `FakeExecutionClient` and an optional client id on `ProbeStrategy.Submit`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## venue-account-follows-routing

Branch: https://github.com/Sireadell/bytex/tree/sireadell-venue-account-follows-routing

### Issue

TITLE: With two execution clients on one venue, risk checks and document sizing read the account that reported last, not the one the orders go to

A node can run two execution clients for one venue, each with its own account: Binance spot (`BINANCE-SPOT`) and USD-M futures (`BINANCE-USDMFUTURES`) are both venue `BINANCE` (docs/integrations/binance.md, "Accounts"). A command without a client id goes to the first client registered for the venue (`OrderCoordinator.cs:134` `_routing.TryAdd`, `ClientFor` at :214). Document strategies never pass a client id.

`Cache.AccountForVenue` (`Cache.cs:1318`) returns whichever account was added last (`Cache.cs:1300` overwrites `_venueAccounts[venue]`). `TradingNode` connects clients in config order (`TradingNode.cs:560-565`), so with `[usdMFutures, spot]` futures orders go to the futures client, but `AccountForVenue(BINANCE)` is the spot cash account. Readers of it:

- `OrderPolicy.cs:726` cash check and `:761` margin check
- document sizing `NodeBase.cs:300` and `:360`, leverage check `DocumentStrategy.cs:285`

Example: futures account 10,000 USDT free, spot 100 USDT and no BTC. A limit sell of 0.010 BTCUSDT-PERP at 50,000 needs 0.010 x 50,000 x 5% = 25 USDT margin on the futures account, so it should go through. Instead OrderPolicy checks it as a spot sale and denies it for missing BTC.

Expected: the futures client receives the order. Actual: `INSUFFICIENT_BALANCE: 0.01000000 BTC required, 0.0... BTC free`.

Test: `TwoAccountsOneVenueTests.Unrouted_order_is_checked_against_the_account_of_the_client_it_goes_to` in `tests/Bytex.Core.Tests/TradingRuntime/TwoAccountsOneVenueTests.cs`.

```text
  Failed Bytex.Core.Tests.TradingRuntime.TwoAccountsOneVenueTests.Unrouted_order_is_checked_against_the_account_of_the_client_it_goes_to [139 ms]
  Error Message:
   Assert.Null() Failure: Value is not null
Expected: null
Actual:   "INSUFFICIENT_BALANCE: 0.01000000 BTC required, 0.0"···
```

Related but different: #2575 (an owed cancel sent to the routed client, not the named one).

### PR

## What and why

Closes #ISSUE

`Cache.AccountForVenue` returned the account that reported last for a venue. Commands without a client id go to the first execution client registered for that venue. On a node with Binance USD-M futures and spot clients, OrderPolicy's cash/margin checks and document sizing read the spot account for futures orders. A short perpetual was denied with `INSUFFICIENT_BALANCE` (no BTC on spot).

When `OrderCoordinator` routes a venue to a client (first registration, `RegisterVenueRouting`), it now passes that client's `AccountId` to the cache (`Cache.RouteVenueAccount`, internal). `AccountIdFor`/`AccountForVenue` use that account once it exists in the cache and otherwise fall back to the old lookup. Deregistering the routed client drops the entry. No public API change.

## Tests

`TwoAccountsOneVenueTests.Unrouted_order_is_checked_against_the_account_of_the_client_it_goes_to` (new) fails without the fix with `INSUFFICIENT_BALANCE: 0.01000000 BTC required...`. `RecordingExecutionClient` takes an optional account id. Bytex.Core.Tests (2062), Bytex.Documents.Tests, Bytex.Backtest.Tests and Bytex.Live.Tests pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
