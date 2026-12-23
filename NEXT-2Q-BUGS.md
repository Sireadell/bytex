# 2 more ByteX bugs ready to post (round 29 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: kucoin-spot-iceberg MEDIUM (same kind as #2153/#3054), binance-futures-index-trigger LOW-MEDIUM.

---

## kucoin-spot-iceberg

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kucoin-spot-iceberg

### Issue

TITLE: KucoinExecutionClient submits spot iceberg orders fully visible (display quantity never sent)

**What happens**

`KucoinExecutionClient` never reads `order.DisplayQuantity`. An iceberg limit (or stop-limit) order is accepted and sent to KuCoin as a plain order, so its whole size sits visible on the book. Nothing is rejected and nothing is logged.

**Where (main 1aa9c57)**

`src/Bytex.Adapters.Kucoin/KucoinExecutionClient.cs:405-466`, `Body(...)`: the limit branch (lines 414-441) writes `price`, `size`, `timeInForce`, `postOnly` and nothing for the display quantity. `Body` is shared by `hf/orders` and `stop-order`, so both paths drop it.

**Expected vs actual**

KuCoin's spot order carries `iceberg` and `visibleSize`; the venue's own order payloads in `tests/Bytex.Adapters.Tests/Fixtures/KucoinPayloads.cs:70` (hf order) and `:76` (stop order) show both fields. Sibling clients map the same engine field: Binance spot sends `icebergQty` (`docs/integrations/binance.md:176`), Kraken spot sends `displayvol`.

Limit buy 0.5 BTC at 50000, `displayQuantity` 0.1:
- expected body: `iceberg: true`, `visibleSize: "0.10000000"`, `size: "0.50000000"`
- actual body: `size: "0.50000000"` and no `iceberg` / `visibleSize`, so 0.5 BTC is shown instead of 0.1.

**Test**

`KucoinExecutionClientTests.An_iceberg_limit_order_shows_only_its_display_quantity` in `tests/Bytex.Adapters.Tests/Kucoin/KucoinExecutionClientTests.cs` (loopback rig, reads the POSTed body).

```text
[xUnit.net 00:00:01.01]     Bytex.Adapters.Tests.Kucoin.KucoinExecutionClientTests.An_iceberg_limit_order_shows_only_its_display_quantity [FAIL]
  Failed Bytex.Adapters.Tests.Kucoin.KucoinExecutionClientTests.An_iceberg_limit_order_shows_only_its_display_quantity [241 ms]
  Error Message:
   the iceberg flag was not sent
Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, Duration: 275 ms - Bytex.Adapters.Tests.dll (net10.0)
```

Related but different venues: #2153 (Kraken spot), #3054 (Gate spot). The KuCoin futures client also ignores the display quantity; not covered here.

### PR

## What and why

`KucoinExecutionClient.Body` never read the order's display quantity, so a spot iceberg limit or stop-limit order went to KuCoin as a plain order with its whole size visible. KuCoin takes `iceberg` and `visibleSize` on both `hf/orders` and `stop-order` (the fields appear in the venue payloads in `KucoinPayloads`). The body now carries `iceberg: true` and `visibleSize` when a display quantity is set, as Binance spot (`icebergQty`) and Kraken spot (`displayvol`) already do.

Closes #ISSUE

## Tests

- `An_iceberg_limit_order_shows_only_its_display_quantity`: fails without the fix ("the iceberg flag was not sent"), passes with it.
- `A_plain_limit_order_is_not_an_iceberg`: guards that a plain limit carries neither field.
- Full `Bytex.Adapters.Tests`: 2511 passed, 0 failed, 5 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## binance-futures-index-trigger

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-futures-index-trigger

### Issue

TITLE: Binance futures sends an IndexPrice or BidAsk stop as workingType=CONTRACT_PRICE, so it triggers on the last price

**What happens**

`BinanceExecutionClient.BuildOrderQuery` (src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:681 on 1aa9c57) picks the futures `workingType` like this: `MarkPrice` (or `Default` with `defaultTriggerType: markPrice`) becomes `MARK_PRICE`, and every other trigger type becomes `CONTRACT_PRICE`. Binance futures' `workingType` has only those two values, so a stop the strategy built with `TriggerType.IndexPrice` or `TriggerType.BidAsk` (both listed in docs/concepts/orders.md as conditional-order triggers) is sent as a last-price stop with no error or warning.

A strategy that chose the index price to keep a protective stop away from last-trade wicks gets a stop that fires on exactly those wicks.

**Expected:** the order is refused locally with a reason naming the trigger type, as this client already refuses things the venue cannot express (quote-sized futures orders, trailing offsets given as a price, unsupported order types). The engine can still emulate an index or bid/ask trigger.
**Actual:** `POST /fapi/v1/order ... type=STOP_MARKET&stopPrice=24000.0&workingType=CONTRACT_PRICE`.

**Test:** `BinanceExecutionCommandTests.A_futures_stop_on_a_trigger_the_venue_cannot_watch_is_refused_locally` (tests/Bytex.Adapters.Tests/Binance/BinanceExecutionCommandTests.cs), loopback rig, USD-M futures, IndexPrice and BidAsk cases.

```text
Failed ...A_futures_stop_on_a_trigger_the_venue_cannot_watch_is_refused_locally(trigger: IndexPrice)
   Assert.Empty() Failure: Collection was not empty
Collection: [RecordedRequest { Method = POST, Path = /fapi/v1/order, RawQuery = symbol=BTCUSDT&side=SELL&newClientOrderId=O-20231114-221320-001-001-1&newOrderRespType=ACK&quantity=0.500&type=STOP_MARKET&stopPrice=24000.0&workingType=CONTRACT_PRICE&... }]
Failed ...A_futures_stop_on_a_trigger_the_venue_cannot_watch_is_refused_locally(trigger: BidAsk)
   Assert.Empty() Failure: Collection was not empty
Collection: [RecordedRequest { Method = POST, Path = /fapi/v1/order, RawQuery = ...&type=STOP_MARKET&stopPrice=24000.0&workingType=CONTRACT_PRICE&... }]
Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2
```

Related but different: #2669 (trailing stop sent without workingType), #2677 (reports carry TriggerType.Default), #1754 (KuCoin futures forces trade/index stops to mark).

### PR

## What and why

Binance futures `workingType` takes `MARK_PRICE` or `CONTRACT_PRICE` only. `BuildOrderQuery` sent every trigger type other than `MarkPrice` as `CONTRACT_PRICE`, so a stop asking for `IndexPrice` or `BidAsk` triggered on the last price instead. The client now refuses such an order locally with a reason naming the trigger type, before any request, the same way it refuses quote-sized futures orders and price trailing offsets. `LastPrice`, `MarkPrice` and `Default` are unchanged.

Closes #ISSUE

## Tests

`BinanceExecutionCommandTests.A_futures_stop_on_a_trigger_the_venue_cannot_watch_is_refused_locally` (IndexPrice, BidAsk) fails on main (the stop is posted with `workingType=CONTRACT_PRICE`) and passes with the fix. Bytex.Adapters.Tests: 2511 passed, 5 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
