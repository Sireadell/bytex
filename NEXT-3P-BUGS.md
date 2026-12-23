# 3 more ByteX bugs ready to post (round 28 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. All three tests fail on 1aa9c57 (checked Dec 23). Impact: kraken-futures-trigger-signal MEDIUM, kraken-futures-book-deltas MEDIUM, modify-instrument-notional LOW.

---

## kraken-futures-trigger-signal

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-futures-trigger-signal

### Issue

TITLE: Kraken futures sends every stop with triggerSignal=mark, ignoring a stop's LastPrice or IndexPrice trigger type

**What happens**

`KrakenFuturesExecutionClient` places every stop and take-profit with `triggerSignal=mark`, whatever `TriggerType` the order carries. A `StopMarket` built with `TriggerType.LastPrice` or `TriggerType.IndexPrice` reaches the venue as a mark-price stop. The order is accepted and nothing says its trigger was changed, so the stop fires on a different price from the one the strategy chose and backtested. A `TriggerType.BidAsk` stop, which this venue cannot do, is also sent as a mark-price stop instead of being rejected.

**Where** (main 1aa9c57)

- `src/Bytex.Adapters.Kraken/KrakenFuturesExecutionClient.cs:50`: `public const string TriggerSignal = "mark";`
- `src/Bytex.Adapters.Kraken/KrakenFuturesExecutionClient.cs:644`: `form["triggerSignal"] = KrakenFuturesOrders.TriggerSignal;` (`order.TriggerType` is never read)

The adapter's own comment at line 46 says the venue offers last, index and mark. Mark is a sensible choice for `TriggerType.Default`, but an order that names a price should keep it. 1.0.1 already fixed the same thing on KuCoin futures (#1754): `KucoinFuturesExecutionClient` maps LastPrice/IndexPrice/MarkPrice to `stopPriceType` and refuses the rest.

**Expected vs actual**

| Order trigger | Expected `triggerSignal` | Actual |
|---|---|---|
| LastPrice | `last` | `mark` |
| IndexPrice | `index` | `mark` |
| BidAsk | rejected, no request | `mark`, order submitted |

**Test**

`KrakenExecutionClientTests.A_futures_stop_that_names_its_price_watches_that_price` and `A_futures_stop_on_a_price_the_venue_cannot_watch_is_rejected_without_a_request` in `tests/Bytex.Adapters.Tests/Kraken/KrakenExecutionClientTests.cs`. Output on 1aa9c57:

```text
Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.A_futures_stop_that_names_its_price_watches_that_price(trigger: LastPrice, signal: "last") [9 ms]
Assert.Equal() Failure: Strings differ
           ↓ (pos 0)
Expected: "last"
Actual:   "mark"
           ↑ (pos 0)
Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.A_futures_stop_that_names_its_price_watches_that_price(trigger: IndexPrice, signal: "index") [5 ms]
Assert.Equal() Failure: Strings differ
           ↓ (pos 0)
Expected: "index"
Actual:   "mark"
           ↑ (pos 0)
Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.A_futures_stop_on_a_price_the_venue_cannot_watch_is_rejected_without_a_request [12 ms]
Assert.IsType() Failure: Value is not the exact type
Expected: typeof(Bytex.Core.Model.Events.OrderRejected)
Actual:   typeof(Bytex.Core.Model.Events.OrderSubmitted)
Failed!  - Failed:     3, Passed:     2, Skipped:     0, Total:     5, Duration: 258 ms - Bytex.Adapters.Tests.dll (net10.0)
```

Related but different: #642 (unsupported TIF and post-only combinations are sent anyway), #437 (fields left out of Kraken order reports).

### PR

## What and why

Closes #ISSUE

`KrakenFuturesExecutionClient` sent every stop and take-profit with `triggerSignal=mark`, so a stop that asked for `TriggerType.LastPrice` or `IndexPrice` was placed watching the mark price. `KrakenFuturesOrders.TriggerSignal` now maps the order's trigger type: `Default` and `MarkPrice` give `mark` (unchanged), `LastPrice` gives `last`, `IndexPrice` gives `index`. `BidAsk`, which the venue cannot watch, throws `NotSupportedException`, which `SubmitOrderAsync` already turns into `OrderRejected` before any request is sent. This matches what KuCoin futures does with `stopPriceType` in 1.0.1. The Kraken integration doc is updated to match. `KrakenFuturesOrders` is internal, so the public API is unchanged.

## Tests

- `KrakenExecutionClientTests.A_futures_stop_that_names_its_price_watches_that_price` (LastPrice, IndexPrice, MarkPrice): LastPrice and IndexPrice fail without the fix (`Expected: "last"`, `Actual: "mark"`).
- `KrakenExecutionClientTests.A_futures_stop_on_a_price_the_venue_cannot_watch_is_rejected_without_a_request`: fails without the fix (an `OrderSubmitted` arrives, not an `OrderRejected`).
- The existing `A_futures_stop_says_which_price_it_watches` (default trigger, `mark`) still passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## kraken-futures-book-deltas

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-futures-book-deltas

### Issue

TITLE: KrakenFuturesDataClient accepts SubscribeOrderBookDeltas but never publishes OrderBookDeltas

**What happens**

`SubscribeOrderBookDeltas` on the Kraken futures data client subscribes the venue's `book` feed (`src/Bytex.Adapters.Kraken/KrakenFuturesDataClient.cs:224`). It is not refused. But `HandleBookSnapshot` (`:468`) and `HandleBookDelta` (`:490`) only update a private book and call `PublishTop` (`:483`, `:519`), which publishes a `QuoteTick`. No `OrderBookDeltas` is ever published, so a strategy, the sandbox venue or an order book subscribed to PF_XBTUSD depth gets nothing. Only the quote arrives, and quote subscribers already get it from the ticker feed.

In 1.0.1 the same gap was fixed in the Kraken spot client (#1954), KuCoin futures (#427), Gate (#1839) and Hyperliquid (#1952). Kraken futures was not fixed.

**Expected vs actual**

Repo fixture `KrakenPayloads.FuturesBookSnapshot` (3 bids, 3 asks), then `FuturesBookRemovesTopAsk` (sell 83999, qty 0):
- Expected, as for spot (`Spot_depth_publishes_snapshot_update_and_delete_beside_quotes`): a snapshot batch of Clear plus 6 Adds (flags Snapshot|Last), then a batch with one Delete at sell 83999.
- Actual: one QuoteTick for each message, and no OrderBookDeltas.

**Test**

`KrakenDataClientTests.Futures_depth_publishes_snapshot_and_delete_beside_quotes` in `tests/Bytex.Adapters.Tests/Kraken/KrakenDataClientTests.cs`. On main it fails at line 516. That line waits for the snapshot's `OrderBookDeltas` after the quote, and nothing comes before the sink's wait times out:

```text
Failed Bytex.Adapters.Tests.Kraken.KrakenDataClientTests.Futures_depth_publishes_snapshot_and_delete_beside_quotes [15 s]
  Error Message:
   System.OperationCanceledException : The operation was canceled.
  Stack Trace:
     at System.Threading.Channels.AsyncOperation`2.GetResult(Int16 token)
   at Bytex.Adapters.Tests.Support.Wait.NextAsync[T](ChannelReader`1 reader) in tests/Bytex.Adapters.Tests/Support/Harness.cs:line 22
   at Bytex.Adapters.Tests.Kraken.KrakenDataClientTests.Futures_depth_publishes_snapshot_and_delete_beside_quotes() in tests/Bytex.Adapters.Tests/Kraken/KrakenDataClientTests.cs:line 516
```

### PR

## What and why

`KrakenFuturesDataClient` subscribed the venue's `book` feed for `SubscribeOrderBookDeltas` but used it only to build a quote, so depth subscribers never received an `OrderBookDeltas`. The client now publishes:
- the `book_snapshot` as one batch (Clear, then an Add per level, flags Snapshot|Last), and
- each `book` message as one Update or Delete (zero qty).

Both use the venue's `seq` as the sequence. The quote is still published first, as before. This matches the spot client's 1.0.1 behaviour. A delta that arrives before the snapshot is still dropped.

Closes #ISSUE

## Tests

- New: `KrakenDataClientTests.Futures_depth_publishes_snapshot_and_delete_beside_quotes`, built on the existing PF_XBTUSD book fixtures. It fails on main because no `OrderBookDeltas` arrives.
- Updated: `A_futures_book_delta_that_removes_a_level_moves_the_top` now also reads the snapshot's `OrderBookDeltas` before the next quote.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## modify-instrument-notional

Branch: https://github.com/Sireadell/bytex/tree/sireadell-modify-instrument-notional

### Issue

TITLE: OrderPolicy forwards a size or price amendment that takes an order below the instrument's MinNotional or above its MaxNotional

**What happens**
`OrderPolicy.CheckOrder` denies a submission whose value is below `Instrument.MinNotional` or above `Instrument.MaxNotional` (`src/Bytex.Core/Engines/OrderPolicy.cs:689-709` on 1aa9c57). `HandleModifyOrder` (`:556`) checks a base-sized amendment only with `CheckQuantity` (`:594`) and `MaxNotionalPerOrder` (`:622`), so the instrument's notional bounds are never applied to the new size or price. Quote-sized amendments do get them through `CheckQuoteQuantity`. `docs/concepts/risk.md` says modifications are checked for "limits on the new values".

The simulated venues (backtest, sandbox) have no notional check of their own, so there the amended order fills. A live venue rejects it instead of the policy.

**Example** (BTCUSDT, MinNotional 100 USDT, MaxNotional 1,000,000 USDT; resting buy 0.002 @ 50,000 = 100 USDT)
- amend size to 0.001: 0.001 x 50,000 = 50 USDT < 100. Expected `NOTIONAL_LESS_THAN_MIN`; actual: forwarded.
- amend price to 40,000: 0.002 x 40,000 = 80 USDT < 100. Expected `NOTIONAL_LESS_THAN_MIN`; actual: forwarded.
- amend size to 25: 25 x 50,000 = 1,250,000 USDT > 1,000,000. Expected `NOTIONAL_EXCEEDS_MAX`; actual: forwarded.

A reduce-only exit that still fits its position should stay exempt from the minimum, as it is on submission.

**Tests**
`Amendments_are_held_to_the_instrument_notional_bounds` and `An_amended_reducing_exit_keeps_the_notional_floor_exemption` in `tests/Bytex.Core.Tests/Engines/OrderPolicyModifyOrderTests.cs`.

```text
Failed ...Amendments_are_held_to_the_instrument_notional_bounds(quantity: "25.000", price: null, expectedReason: "NOTIONAL_EXCEEDS_MAX")
  Assert.Empty() Failure: Collection was not empty
  Collection: [ModifyOrder { ... ClientOrderId = O-1, VenueOrderId = V-O-1, Quantity = 25.000, Price = , TriggerPrice =  }]
Failed ...Amendments_are_held_to_the_instrument_notional_bounds(quantity: "0.001", price: null, expectedReason: "NOTIONAL_LESS_THAN_MIN")
  Assert.Empty() Failure: Collection was not empty
  Collection: [ModifyOrder { ... ClientOrderId = O-1, VenueOrderId = V-O-1, Quantity = 0.001, Price = , TriggerPrice =  }]
Failed ...Amendments_are_held_to_the_instrument_notional_bounds(quantity: null, price: "40000.00", expectedReason: "NOTIONAL_LESS_THAN_MIN")
  Assert.Empty() Failure: Collection was not empty
  Collection: [ModifyOrder { ... ClientOrderId = O-1, VenueOrderId = V-O-1, Quantity = , Price = 40000.00, TriggerPrice =  }]
Failed ...An_amended_reducing_exit_keeps_the_notional_floor_exemption(reduceOnly: False, quantity: "0.001", accepted: False)
Failed ...An_amended_reducing_exit_keeps_the_notional_floor_exemption(reduceOnly: True, quantity: "0.002", accepted: False)
Failed!  - Failed:     5, Passed:    26, Skipped:     0, Total:    31
```

Related, different: #509 (config `MaxNotionalPerOrder` on amendments), #89 (quote-sized amendments), #2861 (amendment growth vs trading state, margin, position and exposure limits).

### PR

## What and why

`OrderPolicy` held a submission to the instrument's `MinNotional` and `MaxNotional`, but `HandleModifyOrder` skipped both for base-sized orders. A smaller size or a lower price could take a resting order under the venue minimum, and a larger size over its maximum. In backtests and the sandbox the amended order then fills.

The amendment path now checks the amended size at the amended price (or the order's reference price) against the same bounds, through a shared `NotionalBounds` helper that `CheckOrder` also uses. A reduce-only exit whose remaining size still fits its position (or the net holding) keeps the exemption from the minimum that it had on submission. Quote-sized amendments are unchanged: `CheckQuoteQuantity` already covers them.

Closes #ISSUE

## Tests

`OrderPolicyModifyOrderTests.Amendments_are_held_to_the_instrument_notional_bounds` and `An_amended_reducing_exit_keeps_the_notional_floor_exemption`. Five of their cases fail without the fix. Bytex.Core.Tests (2068), Bytex.Documents.Tests (635) and Bytex.Backtest.Tests (1003) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
