On Binance USD-M and COIN-M futures, `aggTrades` refuses a request whose `startTime` and `endTime` are an hour or more apart. The USD-M and COIN-M docs for Compressed/Aggregate Trades List both say the time between them "must be less than 1 hour". Spot has no such rule.

`BinanceDataClient` sends the requested start and end as they are (`src/Bytex.Adapters.Binance/BinanceDataClient.cs:826` on main 3019939). So on a futures account with `UseAggTrades`, asking for the trades of the past three hours, or any window of an hour or more, returns an error and no trades.

**Expected**: the trades in the window, read in spans the venue accepts.
**Actual**: the request fails with the venue's refusal.

## Test

Theory `A_trade_window_of_an_hour_or_more_is_asked_for_in_spans_the_venue_accepts` in `BinanceRecordedTests` serves `aggTrades` with the venue's rule (futures refuse a span of an hour or more, spot accepts any span) and asks for a three hour window. On main the three futures cases fail, and the spot case passes:

```text
(type: UsdMFutures, limit: null, expected: 4, requests: 3)
(type: CoinMFutures, limit: null, expected: 4, requests: 3)
(type: UsdMFutures, limit: 2, expected: 2, requests: 1)
Assert.Null() Failure: Value is not null
Expected: null
Actual:   "window of one hour or more refused"
```
