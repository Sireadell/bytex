# 2 more ByteX bugs ready to post (round 39 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: cache-price-from-book MEDIUM (may be grouped with #1163), mark-bars-not-executable LOW-MEDIUM (may be grouped with #839). Held, not pushed: cache-queue-upsize (live-cache twin of Sireadell's own #2237).

---

## cache-price-from-book

Branch: https://github.com/Sireadell/bytex/tree/sireadell-cache-price-from-book

### Issue

TITLE: Cache.Price ignores the maintained order book, so on a book-only feed OrderPolicy lets market orders past the cash, margin and per-order notional checks

**What happens**

A strategy subscribed only to `SubscribeOrderBookDeltas` (or depth) has its touch in the book the cache maintains (`docs/concepts/data.md`: "mutable L1/L2/L3 book maintained by the cache"). Nothing turns that book into a `QuoteTick`, and `Cache.Price` (`src/Bytex.Core/Caching/Cache.cs:641-692`, main 1aa9c57) reads Bid/Ask/Mid only from the last quote, then bars, then trades. With only a book it returns `null`.

`OrderPolicy.ReferencePrice` (`src/Bytex.Core/Engines/OrderPolicy.cs:1012-1013`) gets its price from `Cache.Price`. A market order has no price of its own, so `Notional(...)` is null and the whole block at line 700 is skipped: `MaxNotionalPerOrder` and `MaxNotional` are not applied, the cash check returns early (line 742), and the margin check (line 761) is skipped. The order goes to the venue unchecked. `risk.md` lists these checks with no exception for book data.

**Expected vs actual**

Book bid 49,990.00 / ask 50,010.00, cash account with 100 USDT free, market buy 1 BTC. The order needs 1 x 50,010 = 50,010 USDT, so it should be denied `INSUFFICIENT_BALANCE`. Actual: it is forwarded. `Cache.Price` Bid/Ask/Mid should be 49,990.00 / 50,010.00 / 50,000.000 (the mid with one extra decimal, as `QuoteTick.Mid`). Actual: null.

**Tests**

- `OrderPolicyDenialMatrixTests.A_market_order_on_a_book_only_feed_is_judged_at_the_book` (tests/Bytex.Core.Tests/Engines/OrderPolicyDenialMatrixTests.cs)
- `CacheMarketDataTests.Price_reads_the_maintained_book_when_no_quote_has_arrived` (tests/Bytex.Core.Tests/Caching/CacheMarketDataTests.cs)

```text
Failed Bytex.Core.Tests.Caching.CacheMarketDataTests.Price_reads_the_maintained_book_when_no_quote_has_arrived(type: Bid, expected: "49990.00")
  Assert.Equal() Failure: Values differ
  Expected: 49990.00
  Actual:   null
(Ask and Mid fail the same way)
Failed Bytex.Core.Tests.Engines.OrderPolicyDenialMatrixTests.A_market_order_on_a_book_only_feed_is_judged_at_the_book
  Assert.Empty() Failure: Collection was not empty
  Collection: [SubmitOrder { ... Order = MarketOrder(BUY 1.000 bx-market:v2/BINANCE/BTCUSDT MARKET GTC, status=Initialized, client_order_id=O-1 ...) ... }]
Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4
```

Related, different: #1163 (book-only backtest end-of-run valuation, handled in `Backtest/Results.cs`), #385 (quote-sized market buy with no price anywhere), #358 (which bar series the fallback reads).

### PR

## What and why

`Cache.Price` read Bid/Ask/Mid only from the last quote, then bars and trades. On a feed of book deltas or depth there is no quote, so it returned null even though the cache holds the book. `OrderPolicy` takes its reference price from `Cache.Price`, so a market order on such a feed passed `MaxNotionalPerOrder`, `MaxNotional`, the cash check and the margin check without being judged.

`Cache.Price` now falls back to the maintained book's best bid / best ask / mid (mid with one extra decimal, as `QuoteTick.Mid`) when there is no quote, before bars and trades. A quote still wins when there is one, and Last and Mark are unchanged.

Closes #ISSUE

## Tests

- `CacheMarketDataTests.Price_reads_the_maintained_book_when_no_quote_has_arrived` and `OrderPolicyDenialMatrixTests.A_market_order_on_a_book_only_feed_is_judged_at_the_book` both fail without the fix.
- Bytex.Core.Tests, Bytex.Backtest.Tests, Bytex.Live.Tests and Bytex.Documents.Tests pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## mark-bars-not-executable

Branch: https://github.com/Sireadell/bytex/tree/sireadell-mark-bars-not-executable

### Issue

TITLE: Backtest venue fills orders and triggers stops on mark-price bars

`BacktestEngine.Dispatch` gives every `Bar` to `SimulatedExchange.ProcessBar` (src/Bytex.Backtest/BacktestEngine.cs:528). `OrderMatchingEngine.ProcessBar` (src/Bytex.Backtest/OrderMatchingEngine.cs:299) then walks the bar's OHLC path and sets the bid, ask and last price from it (`SetPrice(path[i])`, line 342). It never looks at the series' `PriceType`. So a `PriceType.Mark` candle series that a run carries for a signal is treated as prices the market traded at.

A mark price is the venue's valuation, not a price anyone could trade at. The paper venue reaches the same code through `SandboxExecutionClient`.

Repro (linear perp, margin account): quotes at 100.00/100.10, a resting buy limit at 95 and a bid/ask sell stop at 97. Then a one-minute mark bar O100 H100 L94 C96 arrives with volume 0, as venues publish mark candles, while the book stays at 100.00/100.10.

- Expected: both orders still `Accepted`. No quote or trade went below 100.00, so nothing could reach the stop or the limit.
- Actual: the stop is triggered and `Filled` from the mark path. If the mark bar has volume, the limit at 95 is also filled as a maker.

The #839 fix (only the finest bar interval is walked) does not catch this, because the mark series has the same interval as the trade series.

Test: `BarExecutionTests.A_mark_price_bar_neither_fills_a_resting_limit_nor_triggers_a_bid_ask_stop` (tests/Bytex.Backtest.Tests/BarExecutionTests.cs)

```text
  Failed Bytex.Backtest.Tests.BarExecutionTests.A_mark_price_bar_neither_fills_a_resting_limit_nor_triggers_a_bid_ask_stop [981 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Accepted
Actual:   Filled
```

Related but different: #839 (a coarser bar replaying prices; its fix walks only the finest interval, and a mark series has the same interval), #3458 (paper venue never gets mark prices).

### PR

## What and why

The simulated venue walked the OHLC path of every bar as tradable prices, mark-price candles included. A run (or paper session) that carries mark candles for a signal therefore triggered bid/ask stops and filled resting limits at mark prices the book never offered. `OrderMatchingEngine.ProcessBar` now skips a `PriceType.Mark` bar for matching. Due commands still run at its time, and other bar types are unchanged.

Closes #ISSUE

## Tests

`BarExecutionTests.A_mark_price_bar_neither_fills_a_resting_limit_nor_triggers_a_bid_ask_stop` fails on main: the stop is `Filled` instead of `Accepted`. It passes with the fix. The full `Bytex.Backtest.Tests` suite passes (1004 tests).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
