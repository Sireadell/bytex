# 7 more ByteX bugs ready to post (round 14 drafts)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main a0e400c. Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on main on Dec 19.

Posting order: liquidation-id-venues, binance-trailing-working-type, binance-cancel-replace-iceberg, kucoin-spot-triggered-report, hyperliquid-month-bars, binance-report-working-type, gate-futures-stp-canceled. The three Binance fixes edit the same file but merge cleanly. gate-futures-stp-canceled repeats the pattern of Sireadell's own #1808 and rests on Gate's own finish_as list, which the repo docs don't show.

---

## liquidation-id-venues

Branch: https://github.com/Sireadell/bytex/tree/sireadell-liquidation-id-venues

### Issue

TITLE: A backtest throws when one strategy is liquidated on two venues in the same second: both closing orders get the same client order id

**What happens**

`SimulatedExchange.LiquidateIn` (src/Bytex.Backtest/SimulatedExchange.cs:619 on a0e400c) builds the closing order with a fresh `OrderFactory` whose count starts at `_liquidations.Count * LiquidationIdBlock`. `_liquidations` belongs to one venue, so every venue's first liquidation counts from 100,000. A client order id is `O-{yyyyMMdd-HHmmss}-{host}-{strategy}-{count}`. Two venues that liquidate the same strategy in the same second therefore build the same id. The second venue then calls `cache.AddOrder` (line 632), which throws `InvalidOperationException`. The exception leaves `BacktestEngine.Run`, so the run stops. The second position is never closed and no result is produced.

This happens when one strategy holds a perpetual on two simulated venues and one price move takes both below maintenance margin, for example 1-minute bars stamped at the same minute on both venues.

**Expected vs actual** (BTCUSDT-PERP on SIM and on ALT, 2,600 USDT each, 20x, no fees, long 1 @ 50,000 on each)

- At 47,400, equity on each venue is 2,600 - 2,600 = 0, below the 1,185 maintenance margin (2.5% of 47,400). This follows the liquidation rule in docs/concepts/backtesting.md ("Liquidation is modelled at the touch").
- Expected: each venue closes its own position with its own `LIQUIDATION` order, and the run completes.
- Actual: `Order O-20250101-000002-001-001-100001 already exists in the cache.` is thrown from the second venue's liquidation.

**Test**

`LiquidationTests.One_strategy_liquidated_on_two_venues_in_the_same_second_has_both_positions_closed` in tests/Bytex.Backtest.Tests/LiquidationTests.cs:

```text
  Failed Bytex.Backtest.Tests.LiquidationTests.One_strategy_liquidated_on_two_venues_in_the_same_second_has_both_positions_closed [220 ms]
  Error Message:
   System.InvalidOperationException : Order O-20250101-000002-001-001-100001 already exists in the cache.
  Stack Trace:
     at Bytex.Core.Caching.Cache.AddOrder(Order order, Nullable`1 positionId) in src/Bytex.Core/Caching/Cache.cs:line 667
   at Bytex.Backtest.SimulatedExchange.LiquidateIn(Currency currency, Decimal equity, Decimal owed, UnixNanos ts) in src/Bytex.Backtest/SimulatedExchange.cs:line 632
```

Related but different: #531 covers repeated liquidations while a closing order is in flight on one venue. This one is an id collision between venues.

### PR

## What and why

`SimulatedExchange.LiquidateIn` numbered its closing orders from the venue's own liquidation count. Each venue keeps its own count, and the id carries only the second, the host and the strategy. So two venues that liquidated the same strategy in the same second built the same client order id. The engine's cache refused the second order with `InvalidOperationException`. That stopped the run and left the second position open.

The closing order's id now comes from the same generator, but any id the cache already holds is skipped. The first liquidation on a venue keeps the id it had before. Only a collision moves to the next number.

Closes #ISSUE

## Tests

- New `LiquidationTests.One_strategy_liquidated_on_two_venues_in_the_same_second_has_both_positions_closed` (tests/Bytex.Backtest.Tests/LiquidationTests.cs). It fails without the fix: `Order O-20250101-000002-001-001-100001 already exists in the cache.`
- `dotnet test tests/Bytex.Backtest.Tests` passes (729), including the existing liquidation tests.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## binance-trailing-working-type

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-trailing-working-type

### Issue

TITLE: Binance futures: a trailing stop set to follow the mark price is sent without workingType, so it trails the last price

## What happens

`BinanceExecutionClient.BuildOrderQuery` works out the futures working type from the order's trigger type and the configured `defaultTriggerType` (line 550), but only adds it to the request when the query holds a `stopPrice` (`src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:625` on main a0e400c). A `TRAILING_STOP_MARKET` (built at line 591) has `callbackRate` and `activationPrice` and no `stopPrice`, so `workingType` is never sent for it.

The venue then uses its default, `CONTRACT_PRICE`. Binance's New Order docs say `activationPrice` defaults to the latest price "supporting different workingType", and the trailing trigger is checked against that price. So a trailing stop that the strategy asked to follow the mark price, by `TriggerType.MarkPrice` on the order or `defaultTriggerType: markPrice` in the config (docs/integrations/binance.md, Configuration), activates and trails on the last traded price instead. Every other futures stop type gets the right working type.

## Expected vs actual

USD-M trailing stop, 150 bps, activation 26000:

| order trigger | configured default | expected `workingType` | sent |
|---|---|---|---|
| MarkPrice | LastPrice | MARK_PRICE | (missing) |
| Default | MarkPrice | MARK_PRICE | (missing) |
| LastPrice | MarkPrice | CONTRACT_PRICE | (missing) |

## Test

`A_futures_trailing_stop_is_sent_with_the_working_type_of_its_trigger` in `tests/Bytex.Adapters.Tests/Binance/BinanceExecutionCommandTests.cs`:

```text
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionCommandTests.A_futures_trailing_stop_is_sent_with_the_working_type_of_its_trigger(trigger: Default, configured: MarkPrice, expected: "MARK_PRICE") [145 ms]
   Assert.Equal() Failure: Strings differ
Expected: "MARK_PRICE"
Actual:   null
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionCommandTests.A_futures_trailing_stop_is_sent_with_the_working_type_of_its_trigger(trigger: LastPrice, configured: MarkPrice, expected: "CONTRACT_PRICE") [8 ms]
   Assert.Equal() Failure: Strings differ
Expected: "CONTRACT_PRICE"
Actual:   null
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionCommandTests.A_futures_trailing_stop_is_sent_with_the_working_type_of_its_trigger(trigger: MarkPrice, configured: LastPrice, expected: "MARK_PRICE") [2 ms]
   Assert.Equal() Failure: Strings differ
Expected: "MARK_PRICE"
Actual:   null
Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 183 ms - Bytex.Adapters.Tests.dll (net10.0)
```

### PR

## What and why

Futures trailing stops are now sent with `workingType`, worked out the same way as for the other futures stops (the order's trigger type, then the configured `defaultTriggerType`). The parameter used to be added only when the query held a `stopPrice`, which a `TRAILING_STOP_MARKET` does not have, so a trailing stop meant to follow the mark price was activated and trailed on the contract price.

Closes #ISSUE

## Tests

`BinanceExecutionCommandTests.A_futures_trailing_stop_is_sent_with_the_working_type_of_its_trigger` (3 cases) fails without the fix (`workingType` missing) and passes with it. The full `Bytex.Adapters.Tests` project passes (2048 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## binance-cancel-replace-iceberg

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-cancel-replace-iceberg

### Issue

TITLE: Binance spot: modifying an iceberg order replaces it with a fully displayed order (cancelReplace drops icebergQty)

## What happens

On spot, `BinanceExecutionClient.ModifyOrderAsync` modifies a limit order with `POST /api/v3/order/cancelReplace` (`src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:673-685` on main a0e400c). The venue cancels the order and places a new one built only from the request's parameters. Submission sends `icebergQty` for an order with a `DisplayQuantity` (line 567, and docs/integrations/binance.md: "iceberg via `icebergQty`"), but the cancel-replace request never does.

So re-pricing an iceberg (for example 0.5 BTC showing 0.1) cancels it and places a plain LIMIT for 0.5 BTC that shows the full 0.5 on the book. The engine still holds the order with `DisplayQuantity` 0.1 and gets `OrderUpdated` for the new price, so nothing says the hidden size is now public.

## Expected vs actual

Modify a spot iceberg (quantity 0.5, display 0.1) to price 24900:

- expected: `type=LIMIT&timeInForce=GTC&quantity=0.5&price=24900&icebergQty=0.1`
- actual: same request with no `icebergQty`, so the replacement shows all 0.5

## Test

`Spot_modification_of_an_iceberg_keeps_its_displayed_quantity` in `tests/Bytex.Adapters.Tests/Binance/BinanceExecutionCommandTests.cs`:

```text
Failed Bytex.Adapters.Tests.Binance.BinanceExecutionCommandTests.Spot_modification_of_an_iceberg_keeps_its_displayed_quantity
  Error Message:
   parameter 'icebergQty' is missing from symbol=BTCUSDT&side=BUY&type=LIMIT&cancelReplaceMode=STOP_ON_FAILURE&cancelOrigClientOrderId=O-20231114-221320-001-001-1&timeInForce=GTC&quantity=0.50000&price=24900.00&newClientOrderId=O-20231114-221320-001-001-1&timestamp=...&recvWindow=7000&signature=...
```

This is separate from #966 (type and time in force on the same request) and #1064 (filled quantity re-placed). It is about the display quantity.

### PR

## What and why

A spot cancel-replace now sends `icebergQty` when the order being modified has a display quantity. The venue builds the replacement only from the request, so without it a re-priced iceberg was replaced by an order showing its whole size, while the engine still held it as an iceberg.

Closes #ISSUE

## Tests

`BinanceExecutionCommandTests.Spot_modification_of_an_iceberg_keeps_its_displayed_quantity` fails without the fix (`icebergQty` missing from the cancelReplace request) and passes with it. The full `Bytex.Adapters.Tests` project passes (2046 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## kucoin-spot-triggered-report

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kucoin-spot-triggered-report

### Issue

TITLE: KucoinExecutionClient reports a spot stop that has triggered as Accepted, so after a reconnect it is cancelled in the stop order list

**What happens**

A KuCoin spot stop order sits in the venue's stop order list until it triggers; then the venue turns it into a plain order (class summary of `KucoinExecutionClient`, and `docs/integrations/kucoin.md`, "A stop order lives in the venue's stop order list until it triggers"). When the trigger happens while the private stream is down, the node learns about it only from `GenerateOrderStatusReportsAsync` / `GenerateOrderStatusReportAsync`, which read `hf/orders/active` and the stop order list.

`ParseOrder` (src/Bytex.Adapters.Kucoin/KucoinExecutionClient.cs:774 on a0e400c) reports the node's stop order found in `hf/orders/active` as `Accepted` and never sets `TsTriggered`. `OrderCoordinator.ReconcileOrderReport` only emits `OrderTriggered` when the report carries `TsTriggered` (OrderCoordinator.cs:1064), so the engine keeps the order as an untriggered, accepted stop. `IsUntriggeredStop` (line 480) then sends every cancel of it to `stop-order/cancelOrderByClientOid` (line 625). The venue no longer has the order there, the cancel is refused, and the live order keeps working.

**Expected vs actual**

A stop order `O` (StopLimit sell, trigger 49 000, limit 48 900) appears in `hf/orders/active` with `createdAt` 1729235902748 and nothing filled; the stop order list is empty.

- Expected: status `Triggered`, `TsTriggered` = 1729235902748 ms (the plain order is created at the trigger).
- Actual: status `Accepted`, `TsTriggered` null.

**Test**

`KucoinExecutionClientTests.A_stop_order_found_among_the_plain_orders_is_reported_as_triggered` in tests/Bytex.Adapters.Tests/Kucoin/KucoinExecutionClientTests.cs

```text
Assert.Equal() Failure: Values differ
Expected: Triggered
Actual:   Accepted
```

Related but different: #1936 / PR #1937 remember a stop the venue says it triggered on the stream. Here no stream event arrives (the stop triggered while the stream was down), so only the order status report can tell the node, and it reports the order as Accepted.

### PR

## What and why

`KucoinExecutionClient.ParseOrder` now reports a stop order found among the plain orders (`hf/orders/active` or a single-order lookup) as `Triggered`, with `TsTriggered` set to the time the plain order was created. A spot stop leaves the stop order list when it triggers, so a stop of this node in the plain list has triggered. It used to be reported as `Accepted` with no trigger time, so reconciliation after a reconnect kept the engine's stop untriggered and later cancels went to the stop order list, where the venue no longer has it.

The order is recognised as a stop either by a `stopPrice` on the plain order or by the engine's cached order (resolved through the replacement-id map) being a stop type.

Closes #ISSUE

## Tests

`KucoinExecutionClientTests.A_stop_order_found_among_the_plain_orders_is_reported_as_triggered` fails without the fix (`Expected: Triggered`, `Actual: Accepted`) and passes with it. The full `Bytex.Adapters.Tests` project passes (2046 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## hyperliquid-month-bars

Branch: https://github.com/Sireadell/bytex/tree/sireadell-hyperliquid-month-bars

### Issue

TITLE: Hyperliquid stamps a month candle 30 days after it opens, in history and on the live stream

A Hyperliquid `1M` candle covers a calendar month. The venue's own `T` on each row is the last millisecond before the first of the next month. The adapter ignores that and stamps the bar at its open plus `SamplingRule.IntervalNanos`. For a month that value is a fixed 30 days (`UnixNanos.DaysPerMonth`).

Where (main a0e400c):
- `src/Bytex.Adapters.Hyperliquid/HyperliquidHistory.cs:122`: a history bar's close is open + `interval`.
- `src/Bytex.Adapters.Hyperliquid/HyperliquidHistory.cs:80`: a start-anchored window reaches back only `intervalMs` (30 days).
- `src/Bytex.Adapters.Hyperliquid/HyperliquidDataClient.cs:437`: a live candle's close is open + `IntervalNanos`.

Effects:
- A 31-day month's bar is stamped a day early: October closes on 31 October, not 1 November. February's bar is stamped on 3 March.
- On the 31st of a month, `BarWindow.Closed` treats the month still forming as closed, because its 30-day stamp is already in the past. `FetchBarsAsync` then returns it as a finished bar.
- A window starting on 1 November asks for candles from 2 October onward, so October's bar, which closes exactly at the start, is never requested.

Expected: each bar's close is the first of the next calendar month, which is the venue's `T` + 1 ms. The same issue was filed for Bybit and OKX in #819.

Tests: `HyperliquidHistoryTests.A_month_bar_closes_when_its_calendar_month_does_and_not_thirty_days_after_it_opens`, `HyperliquidHistoryTests.A_month_window_from_the_first_of_a_month_asks_for_the_month_that_closes_there`, `HyperliquidDataClientTests.A_month_candle_is_stamped_at_the_first_of_the_next_month` (tests/Bytex.Adapters.Tests/Hyperliquid/).

```text
Failed HyperliquidHistoryTests.A_month_bar_closes_when_its_calendar_month_does_and_not_thirty_days_after_it_opens
Expected: ["2026-09-01", "2026-10-01", "2026-11-01", "2026-12-01"]
Actual:   ["2026-08-31", "2026-10-01", "2026-10-31", "2026-12-01", "2026-12-31"]
Failed HyperliquidHistoryTests.A_month_window_from_the_first_of_a_month_asks_for_the_month_that_closes_there
  startTime 2026-10-02T00:00:00.0000000+00:00 leaves October's bar out
Failed HyperliquidDataClientTests.A_month_candle_is_stamped_at_the_first_of_the_next_month
Expected: 2026-11-01T00:00:00.0000000+00:00
Actual:   2026-10-31T00:00:00.0000000+00:00
```

### PR

## What and why

Hyperliquid's `1M` candle covers a calendar month: its `T` is the last millisecond before the next month's first. Before this change, `HyperliquidHistory` and `HyperliquidDataClient` stamped a month bar at its open plus a fixed 30 days. October's bar closed on 31 October. On the 31st, the month still forming passed `BarWindow.Closed` and came back as a closed bar. A start-anchored month window also reached back only 30 days, so it left out the bar that closes at the start.

Two internal helpers, `HyperliquidVenue.CloseMs` and `HyperliquidVenue.OpenMs`, step a month candle by calendar months (`AddMonths`). Bar stamps in history and on the live stream use them, and so does the start of a history window. History rows are now bounded by their open against the window's end. They no longer go through `BarWindow.Closed`'s end test, which counts back a fixed interval from the close and would misplace a month candle's open. Every other bar length is unchanged.

Closes #ISSUE

## Tests

Three tests fail without the fix:
- `HyperliquidHistoryTests.A_month_bar_closes_when_its_calendar_month_does_and_not_thirty_days_after_it_opens`
- `HyperliquidHistoryTests.A_month_window_from_the_first_of_a_month_asks_for_the_month_that_closes_there`
- `HyperliquidDataClientTests.A_month_candle_is_stamped_at_the_first_of_the_next_month`

Without the fix the first one fails with `Actual: ["2026-08-31", "2026-10-01", "2026-10-31", "2026-12-01", "2026-12-31"]`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## binance-report-working-type

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-report-working-type

### Issue

TITLE: Binance futures order status reports give every stop the default trigger type, dropping MARK_PRICE

## What happens

`BinanceExecutionClient.ParseOrderReport` (`src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:837-866` on main a0e400c) builds every `OrderStatusReport` with `TriggerType.Default` (line 864). It never reads the `workingType` field that the futures order endpoints return with each order.

Submission writes that field from the order's trigger type (line 550): `MarkPrice` is sent as `MARK_PRICE` and `LastPrice` as `CONTRACT_PRICE`. Reading it back drops it. So a stop placed to follow the mark price is reported as following the default trigger. When reconciliation adopts the order (after a restart without a persistent cache, or for an order placed outside the node), `OrderCoordinator.CreateExternalOrder` passes `report.TriggerType` into the rebuilt stop (OrderCoordinator.cs:1143-1147), and the node then holds a mark-price stop as a default-trigger stop. #1657 fixed the same loss for Bybit reports.

## Expected vs actual

`GET /fapi/v1/order` row with `"stopPrice":"24000.0"`:

| type | workingType | expected TriggerType | actual |
|---|---|---|---|
| STOP_MARKET | MARK_PRICE | MarkPrice | Default |
| STOP_MARKET | CONTRACT_PRICE | LastPrice | Default |
| TAKE_PROFIT_MARKET | MARK_PRICE | MarkPrice | Default |

The expected values are the reverse of the mapping submission uses.

## Test

`A_futures_stop_is_reported_with_the_trigger_its_working_type_names` in `tests/Bytex.Adapters.Tests/Binance/BinanceExecutionReportTests.cs`:

```text
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionReportTests.A_futures_stop_is_reported_with_the_trigger_its_working_type_names(type: "STOP_MARKET", workingType: "CONTRACT_PRICE", expected: LastPrice) [125 ms]
   Assert.Equal() Failure: Values differ
Expected: LastPrice
Actual:   Default
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionReportTests.A_futures_stop_is_reported_with_the_trigger_its_working_type_names(type: "STOP_MARKET", workingType: "MARK_PRICE", expected: MarkPrice) [11 ms]
   Assert.Equal() Failure: Values differ
Expected: MarkPrice
Actual:   Default
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionReportTests.A_futures_stop_is_reported_with_the_trigger_its_working_type_names(type: "TAKE_PROFIT_MARKET", workingType: "MARK_PRICE", expected: MarkPrice) [3 ms]
   Assert.Equal() Failure: Values differ
Expected: MarkPrice
Actual:   Default
Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 192 ms - Bytex.Adapters.Tests.dll (net10.0)
```

### PR

## What and why

Binance futures order status reports now carry the stop's trigger type, read from `workingType` the way submission writes it: `MARK_PRICE` becomes `TriggerType.MarkPrice` and `CONTRACT_PRICE` becomes `TriggerType.LastPrice`. Before this, every report said `TriggerType.Default`, so an order adopted at reconciliation lost its mark-price trigger. Orders without a trigger (no stop price, not trailing) and spot orders keep `Default`.

Closes #ISSUE

## Tests

`BinanceExecutionReportTests.A_futures_stop_is_reported_with_the_trigger_its_working_type_names` (3 cases) fails without the fix (`Default`) and passes with it. The full `Bytex.Adapters.Tests` project passes (2048 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## gate-futures-stp-canceled

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gate-futures-stp-canceled

### Issue

TITLE: Gate futures reports an order cancelled by self-trade prevention (finish_as "stp") as expired

Gate finishes a perpetual or dated order with `finish_as: "stp"` when it cancels the order because it would have traded with an order of the same account (self-trade prevention). `GateFuturesExecutionClient` (and `GateDeliveryExecutionClient`, which inherits it) maps that value to Expired in both places it reads `finish_as`:

- the `futures.orders` stream, `HandleOrderChange`: `src/Bytex.Adapters.Gate/GateFuturesExecutionClient.cs:361-379` on main a0e400c, where `stp` falls to `default:` and emits `OrderExpired`;
- the order status report, `ParseOrder`: same file, line 913 (`_ => OrderStatus.Expired`).

Expected: `OrderCanceled` / `OrderStatus.Canceled`. Gate's own `finish_as` list describes `stp` as cancelled because of self-trade prevention, nothing timed out, and the spot client in the same adapter already maps `stp` to a cancel (`GateExecutionClient.cs:228`). The three values covered by #1569 (liquidated, auto_deleveraged, reduce_out) do not include `stp`, and #1569 does not touch the stream path.

Tests (tests/Bytex.Adapters.Tests/Gate/GateExecutionClientTests.cs):
`A_perpetual_order_the_venue_cancelled_for_self_trade_prevention_is_reported_canceled` and `A_perpetual_self_trade_prevention_cancel_on_the_stream_is_a_cancel`.

Output on main:
```text
Failed Bytex.Adapters.Tests.Gate.GateExecutionClientTests.A_perpetual_order_the_venue_cancelled_for_self_trade_prevention_is_reported_canceled
   Assert.Equal() Failure: Values differ
Expected: Canceled
Actual:   Expired
Failed Bytex.Adapters.Tests.Gate.GateExecutionClientTests.A_perpetual_self_trade_prevention_cancel_on_the_stream_is_a_cancel
   Assert.IsType() Failure: Value is not the exact type
Expected: typeof(Bytex.Core.Model.Events.OrderCanceled)
Actual:   typeof(Bytex.Core.Model.Events.OrderExpired)
```

### PR

## What and why

Gate finishes a perpetual or dated order with `finish_as: "stp"` when it cancels it for self-trade prevention. `GateFuturesExecutionClient` read that as Expired on the `futures.orders` stream and in `ParseOrder`; the spot client already reads the same value as a cancel. This adds `stp` to the cancel cases in both places, so the stream emits `OrderCanceled` and the status report says `Canceled`. The delivery client inherits the fix.

Closes #ISSUE

## Tests

`A_perpetual_order_the_venue_cancelled_for_self_trade_prevention_is_reported_canceled` and `A_perpetual_self_trade_prevention_cancel_on_the_stream_is_a_cancel` in `tests/Bytex.Adapters.Tests/Gate/GateExecutionClientTests.cs` fail on main (Expired) and pass with the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

