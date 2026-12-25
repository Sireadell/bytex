# 6 more ByteX bugs ready to post (rounds 51-53, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d), except binance-coinm-algo-orders, which is stacked on Sireadell's open #3470 branch (78ce2e1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each test fails on 1aa9c57 (coinm: on the #3470 branch), checked Dec 25. The six merge cleanly with each other and with the Dec 25 posts.

---

## binance-coinm-algo-orders

Impact: HIGH. Stacked on #3470 (USD-M twin, Sireadell's, still open): the PR against main will show both commits; its body says it builds on #3470. Rests on Binance's COIN-M docs and the 2026-11-27 change log.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-coinm-algo-orders

### Issue

TITLE: Binance COIN-M futures: every stop, take-profit and trailing stop is sent to /dapi/v1/order, which now refuses them with -4120

## What happens

`BinanceExecutionClient.SubmitOrderAsync` (src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:583 on main 1aa9c57) posts every coin-margined order to `OrderPath` (`/dapi/v1/order`, line 68). `BuildOrderQuery` (lines 702-750) maps StopMarket, StopLimit, MarketIfTouched, LimitIfTouched and TrailingStopMarket to `STOP_MARKET`, `STOP`, `TAKE_PROFIT_MARKET`, `TAKE_PROFIT` and `TRAILING_STOP_MARKET`, using `stopPrice`, `activationPrice` and `newClientOrderId`. `CancelOrderAsync` (line 889) only deletes on `/dapi/v1/order`, and the user stream (line 353) has no `ALGO_UPDATE` case.

## Expected vs actual

Binance's COIN-M New Order reference (`POST /dapi/v1/order`), `type` field: "After CM migration, stop-type values (STOP, STOP_MARKET, TAKE_PROFIT, TAKE_PROFIT_MARKET, TRAILING_STOP_MARKET) are no longer accepted by this endpoint and will return -4120. Use the new /dapi/v1/algoOrder endpoint instead." The derivatives change log, 2026-11-27, adds `POST/DELETE /dapi/v1/algoOrder` (`algoType=CONDITIONAL`, `triggerPrice`, `activatePrice`, `clientAlgoId`) and the `ALGO_UPDATE` user-data event for COIN-M.

- Expected: a COIN-M stop is placed on `/dapi/v1/algoOrder` and rests at the venue.
- Actual: the venue rejects every one, so on BTCUSD_PERP or any quarterly a strategy's stop-loss never exists.

This is the coin-margined twin of #3469. That report and its PR #3470 cover USD-M only and leave COIN-M unchanged.

## Test

`BinanceExecutionCommandTests.Coinm_conditional_orders_are_posted_to_the_algo_order_endpoint` (five order kinds) fails on main. So do `An_untriggered_coinm_stop_is_cancelled_on_the_algo_order_endpoint` and `BinanceExecutionStreamTests.Coinm_algo_updates_drive_a_stop_through_acceptance_trigger_and_fill`. All three are added in the fix PR.

```text
Assert.Equal() Failure: Strings differ
Expected: "/dapi/v1/algoOrder"
Actual:   "/dapi/v1/order"
```

Related but different: #3469 / #3470 (USD-M only).

### PR

TITLE: fix(binance): place COIN-M conditional orders on the algo order endpoint

## What and why

Closes #ISSUE.

Binance's coin-margined `/dapi/v1/order` now refuses STOP, STOP_MARKET, TAKE_PROFIT, TAKE_PROFIT_MARKET and TRAILING_STOP_MARKET with -4120 and sends them to `/dapi/v1/algoOrder`, which the venue added on 2026-11-27. Every COIN-M stop and take-profit the client sent was therefore rejected.

This builds on #3470, which moved the USD-M family to the algo service. The same routing now covers both futures families:
- The algo path is the family's own prefix + `/algoOrder` (`/fapi/v1` or `/dapi/v1`), and the five conditional types go there on both families.
- `ALGO_UPDATE` is handled on both families.
- Cancelling an untriggered COIN-M stop goes to `DELETE /dapi/v1/algoOrder`, the same way it does on USD-M.
- The algo placement uses the non-retrying placement transport on either host.
- docs/integrations/binance.md says so.

Spot and plain market and limit orders are unchanged.

## Tests

- `Coinm_conditional_orders_are_posted_to_the_algo_order_endpoint` (5 cases) fails on main with `Expected: "/dapi/v1/algoOrder" Actual: "/dapi/v1/order"`.
- `An_untriggered_coinm_stop_is_cancelled_on_the_algo_order_endpoint` fails on main with the same path error.
- `Coinm_algo_updates_drive_a_stop_through_acceptance_trigger_and_fill` gets no event on main (time-out).
- With the fix, Bytex.Adapters.Tests: 2519 passed, 5 skipped, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## binance-depth-snapshot-weight

Impact: MEDIUM. Weight tables checked on Binance's official docs Dec 25.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-depth-snapshot-weight

### Issue

TITLE: BinanceDataClient charges every depth snapshot a weight of 5, whatever its depth, so deep books overrun the venue's request budget

`BinanceDataClient.SendBookSnapshotAsync` (src/Bytex.Adapters.Binance/BinanceDataClient.cs:503 on 1aa9c57) sends `GET /depth` with the limit it picked (up to 1,000), but always charges the client's rate limiter `BinanceVenue.Weights.BookSnapshot`, a flat 5 (BinanceCommon.cs:401). The comment on `Weights` says these are the weights "as its documentation states it", and that a wrong weight gets the key banned, not an error.

Binance scales the snapshot weight with the depth:
- Spot `/api/v3/depth`: 1-100 levels 5, 101-500 levels 25, 501-1000 levels 50.
- USD-M `/fapi/v1/depth`: 5/10/20/50 levels 2, 100 levels 5, 500 levels 10, 1000 levels 20.

So a spot book subscribed at 1,000 levels costs the venue 50 but the budget 5. The budget is 1,100 a minute. A node that re-seeds 22 such books after a reconnect spends 1,100 of the venue's 1,200 weight while the limiter counts 110 and lets klines, trades and order queries through. The venue then answers 429 and then 418 (an IP ban).

Test: `BinanceDataClientStreamTests.A_book_snapshot_is_charged_the_weight_the_venue_charges_for_its_depth` (tests/Bytex.Adapters.Tests/Binance/BinanceDataClientStreamTests.cs). It reads how much weight the limiter took for one snapshot. Expected values come from the venue's tables above. On 1aa9c57:

```text
  Failed ...A_book_snapshot_is_charged_the_weight_the_venue_charges_for_its_depth(type: Spot, depth: 500, weight: 25)
Expected: 25
Actual:   5
  Failed ...(type: UsdMFutures, depth: 500, weight: 10)
Expected: 10
Actual:   5
  Failed ...(type: UsdMFutures, depth: 1000, weight: 20)
Expected: 20
Actual:   5
  Failed ...(type: Spot, depth: 1000, weight: 50)
Expected: 50
Actual:   5
  Failed ...(type: UsdMFutures, depth: 20, weight: 2)
Expected: 2
Actual:   5
Failed!  - Failed:     5, Passed:     1, Skipped:     0, Total:     6
```

Related but different: #3403 (one limiter per client instead of per venue), #1355 (futures depth limits the venue refuses), #4688 (depth sequence gaps).

### PR

## What and why

Closes #ISSUE

`SendBookSnapshotAsync` charged every `GET /depth` a flat weight of 5. The venue charges by depth: spot 25 for up to 500 levels and 50 for up to 1,000; futures 2, 5, 10 or 20 for 50, 100, 500 or 1,000 levels. So a few deep books could exceed the venue's per-minute weight while the client's limiter still thought it had room, and the venue then rate-limits and bans the IP.

This adds an internal `BinanceVenue.Weights.BookSnapshotFor(accountType, limit)` that follows the venue's tables, and the snapshot request now uses it. The public `BookSnapshot` constant stays unchanged (it is still the weight at the default depth of 100), so the public API does not change.

## Tests

`BinanceDataClientStreamTests.A_book_snapshot_is_charged_the_weight_the_venue_charges_for_its_depth` subscribes one book at a given depth and checks how much weight the client's limiter took for the snapshot, for spot and USD-M at several depths. Five of its six cases fail without the fix (it charges 5 every time).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## cross-market-trigger-notional

Impact: MEDIUM.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cross-market-trigger-notional

### Issue

TITLE: OrderPolicy values a stop that watches another instrument at that instrument's price

An order held in the engine can watch another instrument for its trigger (`TriggerMarketKey`, e.g. buy BTC/USDT when ETH/USDT trades at 2,500). OrderPolicy still values such an order at its trigger price, as if the trigger were a price of the order's own instrument.

Where (main 1aa9c57): `src/Bytex.Core/Engines/OrderPolicy.cs:1012-1013`, `ReferencePrice` returns `order.Price ?? order.TriggerPrice ?? <market price>`. The modify path does the same with `command.TriggerPrice` at line 625. Every value check reads this price: instrument min/max notional, `MaxNotionalPerOrder`, the cash balance check and the margin check (lines 700-770).

Expected vs actual, with `MaxNotionalPerOrder` set:
- Buy 10 BTC/USDT, stop watching ETH/USDT at 2,500.00, BTC ask 50,010.00, cap 100,000. The order costs about 10 x 50,010 = 500,100 USDT, so it should be denied. It is valued at 10 x 2,500 = 25,000 and forwarded.
- Buy 1 ETH/USDT, stop watching BTC/USDT at 60,000.00, ETH ask 2,500.50, cap 10,000. The order costs 2,500.50 USDT and should pass. It is valued at 60,000 and denied.

For a trader: a cross-market stop can slip past a notional cap, a cash check or a margin check, or be refused when it is affordable.

Tests: `A_stop_triggered_on_another_instrument_is_valued_at_its_own_market_not_at_the_trigger` and `A_stop_triggered_on_another_instrument_is_not_denied_for_the_trigger_instruments_price` in `tests/Bytex.Core.Tests/Engines/OrderPolicyPreTradeTests.cs`.

```text
  Failed Bytex.Core.Tests.Engines.OrderPolicyPreTradeTests.A_stop_triggered_on_another_instrument_is_valued_at_its_own_market_not_at_the_trigger [84 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [SubmitOrder { ... MarketKey = bx-market:v2/BINANCE/BTCUSDT, ... Order = StopMarketOrder(BUY 10.000 bx-market:v2/BINANCE/BTCUSDT STOPMARKET GTC trigger 2500.00 [Default], status=Initialized, client_order_id=O-1, ...) ... }]
  Failed Bytex.Core.Tests.Engines.OrderPolicyPreTradeTests.A_stop_triggered_on_another_instrument_is_not_denied_for_the_trigger_instruments_price [11 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [OrderDenied { ... MarketKey = bx-market:v2/BINANCE/ETHUSDT, ClientOrderId = O-1, ... Reason = NOTIONAL_EXCEEDS_MAX_PER_ORDER: 60000.00000000 USDT > 10000 }]
Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2
```

Related but different: #164 (the coordinator indexed held orders by MarketKey instead of TriggerMarketKey), #2990 (sizing reference lost at release).

### PR

## What and why

OrderPolicy valued an order with no limit price at its trigger price, even when the trigger watches another instrument (`TriggerMarketKey`). A BTC buy held until ETH trades at 2,500 was costed at 2,500 per BTC, so the notional, cash and margin checks judged it against the wrong market: some orders slipped past a cap, others were denied when affordable.

`ReferencePrice`, and the notional check on a modify, now use the trigger only when it is a price of the order's own instrument; otherwise they fall back to that instrument's market price, as a market order does.

Closes #ISSUE

## Tests

`OrderPolicyPreTradeTests`:
- `A_stop_triggered_on_another_instrument_is_valued_at_its_own_market_not_at_the_trigger` (fails on main: forwarded instead of NOTIONAL_EXCEEDS_MAX_PER_ORDER)
- `A_stop_triggered_on_another_instrument_is_not_denied_for_the_trigger_instruments_price` (fails on main: denied at 60,000 USDT)

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bybit-option-conditional

Impact: MEDIUM. Rests on Bybit's v5 docs (trigger fields not defined for options); not tried on the live venue.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bybit-option-conditional

### Issue

TITLE: Bybit options: a stop or if-touched order is sent as a plain Market/Limit order with trigger fields the option market does not define

**What happens**

On a `BybitProductType.Option` execution client, `SubmitOrderAsync` accepts `StopMarket`, `StopLimit`, `MarketIfTouched` and `LimitIfTouched` and posts them to `/v5/order/create` exactly as it does for linear: `orderType=Market` or `Limit` plus `triggerPrice`, `triggerDirection` and `triggerBy` (`src/Bytex.Adapters.Bybit/BybitExecutionClient.cs:442-452`, `AddTrigger` at 489-507 on 1aa9c57). Nothing checks the category first.

**Why it is wrong**

Bybit's v5 Place Order docs list `triggerPrice` for Perps & Futures and for spot only, and `triggerDirection` and `triggerBy` as valid for `linear` and `inverse` only. None of the three is defined for `option`. So the order reaches the option market as a plain Market or Limit order carrying fields that market does not take. If the venue drops them, a protective stop on an option fills at once as a market order. If it refuses them, the strategy still only finds out after a signed round trip. The adapter already refuses order types it cannot send (`order type ... is not supported by Bybit`) and quote-sized orders outside spot market. A conditional order on options needs the same local refusal.

**Expected:** the order is rejected locally and no request is sent.
**Actual:** one `/v5/order/create` request with `category=option` and the trigger fields.

**Test:** `BybitInverseAndOptionTests.An_option_conditional_order_is_refused_locally_rather_than_sent_as_a_plain_order` in `tests/Bytex.Adapters.Tests/Bybit/BybitInverseAndOptionTests.cs`. On 1aa9c57:

```text
  Failed Bytex.Adapters.Tests.Bybit.BybitInverseAndOptionTests.An_option_conditional_order_is_refused_locally_rather_than_sent_as_a_plain_order(kind: "stop-market") [3 ms]
   Assert.Empty() Failure: Collection was not empty
Collection: ["{\"category\":\"option\",\"symbol\":\"BTC-25JUN27-"···]
Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4, Duration: 214 ms - Bytex.Adapters.Tests.dll (net10.0)
```

All four kinds (stop-market, stop-limit, market-if-touched, limit-if-touched) fail the same way. Related but different: #3471, where an option order leaves off `reduceOnly`.

### PR

## What and why

On the Bybit option market, `SubmitOrderAsync` sent stop and if-touched orders as a plain `Market`/`Limit` order with `triggerPrice`, `triggerDirection` and `triggerBy`. Bybit documents those fields only for its contract and spot markets. This change refuses a conditional order on an option client before any request is sent, with a reason that names the order type. Linear, inverse and spot are unchanged.

Closes #ISSUE

## Tests

`BybitInverseAndOptionTests.An_option_conditional_order_is_refused_locally_rather_than_sent_as_a_plain_order` covers stop-market, stop-limit, market-if-touched and limit-if-touched. It fails on main (a `/v5/order/create` request is sent) and passes with the fix. The whole `Bytex.Adapters.Tests` project passes: 2513 passed, 5 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## catalog-bars-revisions

Impact: LOW.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-catalog-bars-revisions

### Issue

TITLE: bytex catalog bars lists forming revisions as closed candles and counts them in --summary

`bytex catalog bars` (new in 1.0.1) reads every row of the series, including rows stored with `IsRevision = true`. In the engine those are forming updates of a candle that is still open (docs/concepts/data.md: "`IsRevision` for updates to an open bar"). `BarWindow` drops them (src/Bytex.Core/Model/Data/BarWindow.cs:98) and `HistoricalInputs.OpenTime` refuses them as "not a historical close". The CLI does neither. At src/Bytex.Cli/SnapshotCommands.cs:69-78 each row becomes a `Candle`, which has no revision field. So:

- `--summary` counts revisions as candles, and `last` can be a half-formed candle.
- a page (`--limit N`) can show the forming candle as the newest close, or the same `at` twice.

Example: the archive holds closed minutes 1 and 2 (close 101, 102) and one revision of minute 3 (close 150, created 00:02:30). Expected: `--summary` gives count 2 and last close 102, and `--limit 1` returns the 102 candle. Actual: count 3, and both the summary and the page give the forming 150 candle.

Test: `SnapshotCommandTests.Bar_reads_leave_out_forming_revisions` in tests/Bytex.Cli.Tests/SnapshotCommandTests.cs. On 1aa9c57:

```text
  Failed Bytex.Cli.Tests.SnapshotCommandTests.Bar_reads_leave_out_forming_revisions [646 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 2
Actual:   3
  Stack Trace:
     at Bytex.Cli.Tests.SnapshotCommandTests.Bar_reads_leave_out_forming_revisions() in tests/Bytex.Cli.Tests/SnapshotCommandTests.cs:line 116
```

Related but different: #1715 (BarWindow.Closed, now fixed in core), #1550 and #1528 (indicators and DocumentStrategy fed revisions), #1504 (revision replayed before its original), #2955 (nanosecond bounds in the same command).

### PR

## What and why

`bytex catalog bars` listed rows stored with `IsRevision = true` as ordinary candles. Its output has no field to tell a forming update apart from a close, so `--summary` counted them and its `last` could be a half-formed candle. A page could also show the forming candle as the newest close. The command now skips revisions, as `BarWindow` already does for closed history.

Closes #ISSUE

## Tests

`SnapshotCommandTests.Bar_reads_leave_out_forming_revisions` writes two closed minutes and one revision of the next minute, pins the archive, and checks that `--summary` reports 2 candles ending at the last close and that `--limit 1` returns that close. It fails without the fix (count 3, the forming candle last).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## gate-spot-market-fok

Impact: LOW-MEDIUM. Weakest: same family as Sireadell's FOK reports #884/#939 (limit FOK sent as GTC on other venues), and the Gate doc line was not re-read. Consider holding.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gate-spot-market-fok

### Issue

TITLE: Gate spot sends a fill-or-kill market order as ioc, so it can fill in part

`GateExecutionClient.SubmitOrderAsync` (`src/Bytex.Adapters.Gate/GateExecutionClient.cs:416` on 1aa9c57) sets `time_in_force` to `"ioc"` on every spot market order and never reads the order's own time in force. The engine allows `TimeInForce.Fok` on a market order (`MarketOrder` refuses only GTD and the auction TIFs), and Gate's spot API takes both `ioc` and `fok` on `type=market`.

So a market sale marked fill-or-kill goes out as immediate-or-cancel. On a thin book Gate fills whatever is there and cancels the rest, and the strategy is left holding part of what it meant to sell all at once. The backtest `OrderMatchingEngine` kills a market FOK that cannot fill whole (`OrderMatchingEngine.cs:1358`), so the same strategy gets a partial fill live where its backtest had none.

Expected: `"time_in_force":"fok"` for a market order with `TimeInForce.Fok`, which is what the order says and what the venue accepts. Actual: `"ioc"`.

Test: `A_spot_market_sale_marked_fill_or_kill_is_sent_as_fill_or_kill` in `tests/Bytex.Adapters.Tests/Gate/GateExecutionClientTests.cs`. It submits a spot market sell with `TimeInForce.Fok` and reads the posted body.

```text
  Failed Bytex.Adapters.Tests.Gate.GateExecutionClientTests.A_spot_market_sale_marked_fill_or_kill_is_sent_as_fill_or_kill [200 ms]
  Error Message:
   Assert.Equal() Failure: Strings differ
           ↓ (pos 0)
Expected: "fok"
Actual:   "ioc"
           ↑ (pos 0)
```

Not covered by #3753 or #3560, which are about the limit-order mapping (Day/GTD to gtc, post-only with IOC or FOK).

Related but different: #3753 (Gate limit time in force mapping), #3560 (post-only with FOK sent as poc).

### PR

## What and why

The Gate spot client sent every market order with `time_in_force` `"ioc"`, so a market order marked fill-or-kill could fill in part. Gate's spot API takes `fok` on a market order, and the backtest kills a market FOK that cannot fill whole. The market branch now sends `"fok"` when the order is fill-or-kill and `"ioc"` otherwise.

Closes #ISSUE

## Tests

`A_spot_market_sale_marked_fill_or_kill_is_sent_as_fill_or_kill` in `tests/Bytex.Adapters.Tests/Gate/GateExecutionClientTests.cs` fails on main (`Expected: "fok"`, `Actual: "ioc"`) and passes with the fix. The full `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
