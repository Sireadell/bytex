# 5 more ByteX bugs ready to post (rounds 57-60, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each test fails on 1aa9c57 (checked Dec 25). They merge cleanly with each other.

---

## gate-spot-gt-fee

Impact: MEDIUM. Rests on Gate's SDK trade schema and ccxt (gt_fee is a separate field); Gate's own usertrades page could not be read.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gate-spot-gt-fee

### Issue

TITLE: Gate spot fills paid with GT deduction are booked with zero commission

**What happens**

When a Gate account has GT deduction on, Gate charges a spot trade's fee in GT. The trade then reports the GT amount in `gt_fee`, and `fee` in the trade's own currency is `0`. The spot execution client reads only `fee` and `fee_currency`, so every such fill is booked with a commission of zero:

- streamed fills: `src/Bytex.Adapters.Gate/GateExecutionClient.cs:269` and `:283` (`HandleUserTrade`)
- fill reports from `/spot/my_trades`: `GateExecutionClient.cs:626` and `:635`

The GT the venue took never reaches the fill, so realized P&L, fee totals and statistics leave out the whole trading cost, and the GT balance drops with no fill to explain it.

**Expected vs actual**

Gate's trade schema lists `fee` ("Fee deducted"), `fee_currency`, `point_fee` and `gt_fee` ("GT used to deduct fee") as separate fields. ccxt's Gate `parseTrade` books `gt_fee` as its own fee in GT for the same reason. For a trade with `fee: "0"`, `gt_fee: "0.0312"`:

- expected commission: 0.0312 GT
- actual commission: 0 BTC

**Test**

`A_spot_fill_paid_in_gt_books_the_gt_fee` and `A_spot_fill_report_paid_in_gt_carries_the_gt_fee` in `tests/Bytex.Adapters.Tests/Gate/GateRecordedExecutionTests.cs`. Output on 1aa9c57:

```text
  Failed Bytex.Adapters.Tests.Gate.GateRecordedExecutionTests.A_spot_fill_report_paid_in_gt_carries_the_gt_fee [104 ms]
   Assert.Equal() Failure: Values differ
Expected: Tuple ("GT", 0.0312)
Actual:   Tuple ("BTC", 0)
  Failed Bytex.Adapters.Tests.Gate.GateRecordedExecutionTests.A_spot_fill_paid_in_gt_books_the_gt_fee [19 ms]
   Assert.Equal() Failure: Values differ
Expected: Tuple ("GT", 0.0312)
Actual:   Tuple ("BTC", 0)
```

Related but different: #1583 (Gate futures streamed fills priced at the published rate instead of the fee they carry).

### PR

## What and why

Closes #ISSUE

With GT deduction on, Gate takes a spot fee in GT and reports it in `gt_fee`, with `fee` at zero. `GateExecutionClient` read only `fee`, so those fills, streamed or reported over REST, had no commission. A small private helper `SpotFee` now uses `gt_fee` in GT when it is the only fee charged, and keeps `fee`/`fee_currency` in every other case. Both spot paths (`HandleUserTrade` and `GenerateFillReportsAsync`) use it. Futures is unchanged.

## Tests

- `GateRecordedExecutionTests.A_spot_fill_paid_in_gt_books_the_gt_fee`: fails without the fix (0 BTC instead of 0.0312 GT)
- `GateRecordedExecutionTests.A_spot_fill_report_paid_in_gt_carries_the_gt_fee`: same, for fill reports
- `dotnet test tests/Bytex.Adapters.Tests`: 2511 passed, 5 skipped

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## tardis-next-day-file

Impact: LOW. The one-minute receive lag is a chosen bound.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-tardis-next-day-file

### Issue

TITLE: TardisDataClient misses trades stamped just before midnight when the window ends that day, because the vendor files them under the next day

## What happens

Tardis splits its daily CSV files by `local_timestamp`. Its datasets API docs say: "datasets are ordered and split into daily files by `local_timestamp`". `TardisDataClient` cuts the window on the exchange `timestamp`, but it picks the files to download from the UTC day of `end` (`RowsAsync`, `src/Bytex.Adapters.Tardis/TardisDataClient.cs:523-525` on 1aa9c57). Say the exchange stamps a trade 23:59:59.990 and it is received at 00:00:00.010. That trade is in the next day's file, and that file is never requested. A window that ends late on a day, such as `end = 23:59:59.999999` for "the whole day", silently loses its last trades. Quotes and `book_snapshot_25` rows are lost the same way.

The result also depends on the end in a way it should not. Move `end` 1 µs later, to midnight exactly, and the next day's file is downloaded, so the same trade, stamped 10 ms before the old end, appears.

## Expected vs actual

The window is 2020-04-01 00:00 to 2020-04-01 23:59:59.999999. Trade 2 has exchange time 23:59:59.990, which is inside the window, and local time 2020-04-02 00:00:00.010, which puts it in the 04/02 file. Trade 3 has exchange time 00:00:00.500 on 04/02, which is outside the window.

- Expected: ids `["1", "2"]`
- Actual: `["1"]`. Only `.../2020/04/01/BTCUSDT.csv.gz` is requested.

## Test

`A_window_ending_just_before_midnight_finds_its_last_trades_in_the_next_days_file` in `tests/Bytex.Adapters.Tests/Tardis/TardisDataClientTests.cs`. Output on 1aa9c57:

```text
Failed Bytex.Adapters.Tests.Tardis.TardisDataClientTests.A_window_ending_just_before_midnight_finds_its_last_trades_in_the_next_days_file [115 ms]
  Error Message:
   Assert.Equal() Failure: Collections differ
                                                          ↓ (pos 1)
Expected: <generated>                               ["1", "2"]
Actual:   IteratorSelectIterator<TradeTick, string> ["1"]
```

## Impact

Low. A backtest or history request that ends near midnight is missing the last trades, quotes or depth rows of the day, and nothing reports it.

Related but different: #741 (stopping at the first row past end), #612 (date loop with no start).

### PR

## What and why

Tardis splits its daily files by `local_timestamp`, while `TardisDataClient` cuts the window on the exchange `timestamp`. A row that the exchange stamped just before midnight and that was received after midnight is therefore in the next day's file. `RowsAsync` never downloaded that file, so a window ending late in a day lost its last trades, quotes and book snapshots.

When `end` falls within one minute (`ReceiveLag`) of the next UTC midnight, `RowsAsync` now also reads the next day's file. Any row there with an exchange time past `end` is still filtered out by the loaders. Every other window keeps its single download. With no start, the first day is still counted back from the day of `end`. `incremental_book_L2` is left as it was, because the next file restarts the book at its own snapshot.

Closes #ISSUE

## Tests

`A_window_ending_just_before_midnight_finds_its_last_trades_in_the_next_days_file` (`tests/Bytex.Adapters.Tests/Tardis/TardisDataClientTests.cs`) fails without the fix: it returns `["1"]` where `["1", "2"]` is expected. The existing tests with one-hour windows still make exactly one request.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## kraken-zero-funding-omitted

Impact: LOW. Kraken's futures ticker docs say zero funding fields are not populated.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-zero-funding-omitted

### Issue

TITLE: Kraken futures never publishes a zero funding rate, because the ticker leaves zero rates out

**What happens**

Kraken futures leaves `funding_rate` and `relative_funding_rate` out of a perpetual's `ticker` message when they are zero. The docs say for both fields: "If zero, field is not populated." Every other field is sent on every message ("values for all fields even if the value of only a single field has changed").

`KrakenFuturesDataClient.HandleTicker` (src/Bytex.Adapters.Kraken/KrakenFuturesDataClient.cs:440 on 1aa9c57) publishes a `FundingRateUpdate` only `if (d.Has("relative_funding_rate"))`. So when a perpetual's rate drops to zero, no update goes out. Funding subscribers and the cache keep the last non-zero rate as the current one, and a perpetual whose rate is zero from the start never gets a funding update.

**Expected vs actual**

PF_XBTUSD ticker with `relative_funding_rate: 0.00001089345`, then the same ticker (1 s later) with the four funding fields removed, which is how the venue sends a zero rate:

- expected: quote, mark, index, `FundingRateUpdate(Rate = 0, NextFundingTime = 1790362800000 ms)`
- actual: quote, mark, index, and no funding update. The next item is the trade sent after the ticker.

Impact: LOW. A strategy or paper venue keeps using the old rate (for example +0.0011%/h) after the venue's rate has gone to zero.

**Test**

`KrakenDataClientTests.A_perpetual_ticker_without_a_funding_rate_publishes_a_zero_rate` in tests/Bytex.Adapters.Tests/Kraken/KrakenDataClientTests.cs

```text
Failed Bytex.Adapters.Tests.Kraken.KrakenDataClientTests.A_perpetual_ticker_without_a_funding_rate_publishes_a_zero_rate [168 ms]
  Error Message:
   Assert.IsType() Failure: Value is not the exact type
Expected: typeof(Bytex.Core.Model.Data.FundingRateUpdate)
Actual:   typeof(Bytex.Core.Model.Data.TradeTick)
```

Related but different: #919 (Bybit ticker deltas drop the next funding time) and #4882 (zero mark/index prices on this same ticker).

### PR

## What and why

Kraken futures leaves the funding fields out of a perpetual's ticker when they are zero ("If zero, field is not populated"). `KrakenFuturesDataClient.HandleTicker` published a funding update only when `relative_funding_rate` was present, so a rate that fell to zero was never published and the last non-zero rate stayed current. On a perpetual (`InstrumentClass.Swap`), a ticker with no rate now publishes a rate of 0 with the venue's `next_funding_rate_time`. Dated contracts are unchanged.

Closes #ISSUE

## Tests

`KrakenDataClientTests.A_perpetual_ticker_without_a_funding_rate_publishes_a_zero_rate` sends a normal PF_XBTUSD ticker, then the same ticker without the funding fields, then a trade. It fails on main (the trade arrives where the zero funding update should be) and passes with the fix. The full `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped live tests).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## kucoin-seed-forming-candle

Impact: LOW. The test waits with the same short poll as the repo's existing seed test.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kucoin-seed-forming-candle

### Issue

TITLE: KuCoin spot: first live bar after subscribing is flat with zero volume when the interval had already traded

**What happens**

`KucoinDataClient.SeedAsync` (src/Bytex.Adapters.Kucoin/KucoinDataClient.cs:380-396 on 1aa9c57) seeds a new candle subscription with the interval that is forming now as a flat candle at the last closed bar's close, volume 0. It reads that close through `KucoinHistory.FetchBarsAsync`, which drops the forming row (`close > now`, KucoinHistory.cs:84). The REST answer does contain that row.

The spot candle stream sends nothing until the next trade. If the forming interval traded before the subscription and no trade follows before it ends, the close loop (KucoinDataClient.cs:422-433) publishes the interval as O=H=L=C=previous close with volume 0. The venue's history, and `RequestBars` later on, show the real candle for that interval. A node subscribing on a quiet pair gets a fake first bar after each start or reconnect.

**Expected vs actual**

The venue answers at subscription time, newest first: forming minute `[start, O 100, C 103, H 106, L 98, vol 4]`, previous minute closed at 101. No further trade comes. When the minute closes, the venue's own candle is O 100 / H 106 / L 98 / C 103 / V 4. The client publishes 101 / 101 / 101 / 101 / 0.

**Test**

`KucoinDataClientTests.A_subscription_made_after_the_forming_interval_traded_keeps_that_trading_in_its_bar` (tests/Bytex.Adapters.Tests/Kucoin/KucoinDataClientTests.cs), on 1aa9c57:

```text
  Failed Bytex.Adapters.Tests.Kucoin.KucoinDataClientTests.A_subscription_made_after_the_forming_interval_traded_keeps_that_trading_in_its_bar [1 s]
   Assert.Equal() Failure: Values differ
Expected: Tuple (100.0, 106.0, 98.0, 103.0, 4.00000000)
Actual:   Tuple (101.0, 101.0, 101.0, 101.0, 0.00000000)
```

Related but different: #4363 / #4369 (forming candles kept across a disconnect).

### PR

## What and why

When a spot candle subscription starts, `KucoinDataClient.SeedAsync` now first asks for the venue's candle for the interval forming now. If that interval has traded (a row with volume above 0), the forming candle starts from that row. Otherwise the client keeps the current behaviour: it starts flat at the last closed bar's close.

Before this change, the trading that happened before the subscription was lost. If no trade followed in that interval, the client published it as a flat zero-volume bar at the previous close, which disagrees with the venue's history.

Closes #ISSUE

## Tests

- `KucoinDataClientTests.A_subscription_made_after_the_forming_interval_traded_keeps_that_trading_in_its_bar` fails without the fix (it gets 101/101/101/101/0 where it expects 100/106/98/103/4) and passes with it.
- Every other Kucoin test is unchanged and passes. That includes the existing flat-seed test, `On_a_market_that_has_not_traded_since_the_subscription_bars_start_flat_from_the_last_closed_bar`.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## hyperliquid-min-order-value

Impact: LOW. Hyperliquid's error docs list the 10 USD minimum; an existing test comment said the venue publishes no per-asset minimum.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-hyperliquid-min-order-value

### Issue

TITLE: Hyperliquid perpetuals carry no MinNotional, so orders under the venue's 10 USDC minimum pass the order policy and the paper venue

`HyperliquidInstrumentProvider` builds every perpetual with `MinQuantity` set to one size step and no `MinNotional` (`src/Bytex.Adapters.Hyperliquid/HyperliquidInstrumentProvider.cs:273` on 1aa9c57). The venue refuses any perpetual order worth less than 10 USDC: its API docs (error responses) list "Order must have minimum value of $10." It is one floor for all assets, like the base fees the adapter already hard-codes, so `meta` does not repeat it per asset.

What goes wrong: `OrderPolicy` checks `instrument.MinNotional` for `NOTIONAL_LESS_THAN_MIN`. With nothing there, a 0.0001 BTC order (about 8 USDC at 80,000) or a 5 USDC ETH order gets through the local checks. The live venue then rejects it. A paper or sandbox venue built from the same instrument fills it, so paper results include trades the live venue would never take. The other venues' providers all publish their minimum order value (Binance, Bybit, Bitget, Gate, KuCoin, Kraken).

Expected: each loaded perpetual has `MinNotional` = 10 USDC (Hyperliquid docs). Actual: `MinNotional` is null for every perpetual.

Test: `Every_perpetual_carries_the_venues_ten_dollar_order_minimum` in `tests/Bytex.Adapters.Tests/Hyperliquid/HyperliquidInstrumentTests.cs`. It loads the recorded `meta` payload and reads BTC, ETH, ATOM and SOL.

```text
  Failed Bytex.Adapters.Tests.Hyperliquid.HyperliquidInstrumentTests.Every_perpetual_carries_the_venues_ten_dollar_order_minimum(coin: "ATOM") [108 ms]
  Error Message:
   Assert.NotNull() Failure: Value of type 'Nullable<Money>' does not have a value
  Failed Bytex.Adapters.Tests.Hyperliquid.HyperliquidInstrumentTests.Every_perpetual_carries_the_venues_ten_dollar_order_minimum(coin: "BTC") [10 ms]
  Error Message:
   Assert.NotNull() Failure: Value of type 'Nullable<Money>' does not have a value
  Failed Bytex.Adapters.Tests.Hyperliquid.HyperliquidInstrumentTests.Every_perpetual_carries_the_venues_ten_dollar_order_minimum(coin: "ETH") [2 ms]
  Error Message:
   Assert.NotNull() Failure: Value of type 'Nullable<Money>' does not have a value
  Failed Bytex.Adapters.Tests.Hyperliquid.HyperliquidInstrumentTests.Every_perpetual_carries_the_venues_ten_dollar_order_minimum(coin: "SOL") [1 ms]
  Error Message:
   Assert.NotNull() Failure: Value of type 'Nullable<Money>' does not have a value
Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4
```

Related but different: #1103 (reduce-only exits below MinNotional; the closing exemption still applies here) and #433 (price rounding).

### PR

## What and why

Hyperliquid refuses any perpetual order worth less than 10 USDC ("Order must have minimum value of $10.", Hyperliquid API docs, error responses). The instrument provider published no `MinNotional`, so `OrderPolicy` and paper venues passed orders the venue then rejects. This adds an internal `HyperliquidVenue.MinOrderValue` (10) and sets `MinNotional` to 10 USDC on every perpetual. Reduce-only exits stay exempt through the existing `OrderPolicy` close rule. No public API change.

Closes #ISSUE

## Tests

`HyperliquidInstrumentTests.Every_perpetual_carries_the_venues_ten_dollar_order_minimum` loads the recorded `meta` payload and checks BTC, ETH, ATOM and SOL. It fails on main and passes with the fix. The whole `Bytex.Adapters.Tests` project passes (2513 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
