# 3 more ByteX bugs ready to post (round 50, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each test fails on 1aa9c57 (checked Dec 25). The three touch different files and merge cleanly with each other.

---

## clock-offset-retry-wait

Impact: MEDIUM. Note: the tests use the wall clock and a real 1.5-2 s wait, as VenueClock's existing tests do; on main the offset is always at least half the wait, so the failure is stable.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-clock-offset-retry-wait

### Issue

TITLE: VenueClock charges half of a rate-limiter wait or retry delay to the offset, so signed requests run ahead of the venue

Every adapter measures its venue clock through its normal `HttpClientWrapper` (e.g. `BinanceHttp.ReadVenueTimeMsAsync`, `src/Bytex.Adapters.Binance/BinanceCommon.cs:610`), so the time read first waits in the shared `RateLimiter` (`HttpClientWrapper.cs:257-259`) and, on a 5xx/429/418/timeout, sleeps the backoff or Retry-After and sends again (`HttpClientWrapper.cs:309-310`).

`VenueClock.EnsureFreshAsync` (`src/Bytex.Live/Network/VenueClock.cs:126-134`) stamps `before` ahead of all of that and places the venue's answer at the midpoint of `before..after`. When the request itself is only sent after a wait W, the answer arrives at about `before + W`, so the offset comes out about `+W/2` too high and every signed timestamp runs ahead by that much.

Venues refuse a timestamp that runs ahead by more than about a second whatever the recv window (the class doc says so). So a 2 s Retry-After, a 2 s limiter wait, or a first attempt that timed out before a retry succeeded leaves the node signing ahead: Binance/Bybit refuse with -1021/10002 until a re-measure, and KuCoin and Bitget, which never call `MarkStale`, keep the bad offset for the 30-minute `SyncInterval`.

Expected (host and venue agree, venue answers with the host clock): offset about 0. Actual: half the wait.

Tests: `tests/Bytex.Live.Tests/Network/VenueClockRoundTripTests.cs`
- `A_time_read_that_waited_in_the_rate_limiter_does_not_put_the_host_ahead_of_the_venue` (limiter 1 per 1.5 s, budget already spent)
- `A_time_read_retried_after_a_retry_after_does_not_put_the_host_ahead_of_the_venue` (first answer 429 with `Retry-After: 2`)

On main 1aa9c57:
```text
  Failed Bytex.Live.Tests.Network.VenueClockRoundTripTests.A_time_read_that_waited_in_the_rate_limiter_does_not_put_the_host_ahead_of_the_venue [1 s]
   offset was 760 ms; host and venue agree, so it should be about 0
  Failed Bytex.Live.Tests.Network.VenueClockRoundTripTests.A_time_read_retried_after_a_retry_after_does_not_put_the_host_ahead_of_the_venue [2 s]
   offset was 1003 ms; host and venue agree, so it should be about 0
Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2
```

Related but different: #3404 (request signed before the limiter queue, so the stamp lags), #831, #4394.

### PR

## What and why

Closes #ISSUE

`VenueClock` places the venue's time at the midpoint of the whole read. Adapters read it through `HttpClientWrapper`, so that read can wait in the rate limiter or behind a retry (backoff, Retry-After, a timed-out first attempt) before it is sent, and half of that wait was charged to the offset. The host then signed ahead of the venue, which venues refuse past about a second.

The midpoint can be wrong by up to half the round trip, so a read whose round trip is over one second can't place the venue's time closely enough. `EnsureFreshAsync` now treats such a read like a failed one: it logs, keeps the previous offset and leaves the stale flag as it was, so the next signed request measures again. Private constant, no public API change.

## Tests

`tests/Bytex.Live.Tests/Network/VenueClockRoundTripTests.cs`: a time read that waits in the limiter, and one retried after a 429 with `Retry-After: 2`, both against a loopback venue that answers with the host clock. Both fail on main (offset 760 ms and 1003 ms) and pass with the fix. `Bytex.Live.Tests` passes in full (430 passed, 10 skipped), and so do the adapters' venue-time and recorded tests.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bitget-spot-replace-failure

Impact: HIGH. Note: Sireadell's #1011/#1137 report OKX amend failures that go unreported; different venue and mechanism (a REST answer body here, a stream field there), but a similar symptom.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-spot-replace-failure

### Issue

TITLE: Bitget spot: a cancel-replace the venue answers with success "failure" is treated as done, so the order stays PendingUpdate and later cancels name an order that does not exist

`POST /api/v2/spot/trade/cancel-replace-order` reports its outcome in the data: it answers code `00000` with `{"orderId":...,"clientOid":...,"success":"success"|"failure","msg":...}`. The repo's own test stub already returns this shape with `"success":"success"`.

`BitgetExecutionClient.ModifyOrderAsync` (src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:930-935 on 1aa9c57) throws away the answer. Any 00000 counts as a replacement, so it records `<id>-R` as the order's active venue id (`_spotIds`). When the venue says `failure`:

- no `OrderModifyRejected` is sent, so the order stays `PendingUpdate`
- `CancelOrderAsync` (line 986) and `GenerateOrderStatusReportAsync` send `clientOid=<id>-R`. That order was never placed, so the cancel is refused and the real order stays live at the venue.
- stream pushes for the original id are dropped (non-fill pushes whose clientOid is not the active id), so its later cancel or expiry is never reported

Expected: a `success:"failure"` answer becomes `OrderModifyRejected` carrying the venue's `msg`, and the order keeps its original id.

Test: `Spot_replacement_the_venue_reports_as_failed_is_a_modify_rejection` in tests/Bytex.Adapters.Tests/Bitget/BitgetExecutionClientTests.cs. The stub answers `{"orderId":"","clientOid":"","success":"failure","msg":"Insufficient balance"}`.

```text
Assert.IsType() Failure: Value is not the exact type
Expected: typeof(Bytex.Core.Model.Events.OrderModifyRejected)
Actual:   typeof(Bytex.Core.Model.Events.OrderPendingUpdate)
```

With the rejection check removed, the cancel that follows names the replacement:

```text
Assert.Equal() Failure: Strings differ
Expected: "O-20231114-221320-001-001-1"
Actual:   "O-20231114-221320-001-001-1-R"
```

Related but different: #3754 (PendingUpdate after an HTTP timeout), #3454 (overlapping amend), #1011 (OKX amend failure on the stream).

### PR

## What and why

`ModifyOrderAsync` on Bitget spot now reads the `success` field of the cancel-replace answer. The venue answers a replacement it could not make with code `00000` and `"success":"failure"`. Before this change that counted as a replacement: the order stayed `PendingUpdate`, and cancels and status queries were sent under a `-R` id that does not exist at the venue. Now a `failure` emits `OrderModifyRejected` with the venue's `msg` and the order keeps its current id. If a cancelled push for the original came in while the request was out, it is still replayed by the existing `finally` block.

Closes #ISSUE

## Tests

`BitgetExecutionClientTests.Spot_replacement_the_venue_reports_as_failed_is_a_modify_rejection` fails without the fix (last event is `OrderPendingUpdate`, and the cancel names `<id>-R`). Full `Bytex.Adapters.Tests` passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## gate-delivery-cancel-venue-id

Impact: MEDIUM. Note: rests on Gate's delivery docs naming only the created id for order_id, while the perpetual docs also allow the text id; not tested on the live venue.

Branch: https://github.com/Sireadell/bytex/tree/sireadell-gate-delivery-cancel-venue-id

### Issue

TITLE: Gate delivery cancels an order that has no stream acknowledgement yet by its text id, which the delivery API does not take

**What happens**
`GateDeliveryExecutionClient` inherits `OrderPath` from `GateFuturesExecutionClient` (`src/Bytex.Adapters.Gate/GateFuturesExecutionClient.cs:919` on 1aa9c57). When the command has no venue order id it puts the `t-` text id in the path: `DELETE /delivery/usdt/orders/t-O-1`. The perpetual market takes a text id there. Gate's delivery API does not: its `get_delivery_order` and `cancel_delivery_order` describe `order_id` only as "ID returned when order is successfully created".

An order has no venue id until the private stream sends its first `open` update. `SubmitOrderAsync` (line 605) drops the create answer, which carries that `id`. So a cancel sent in that window names no order at the venue, and the dated order keeps resting. The same happens to `GenerateOrderStatusReportAsync` by client id. With no private stream at all (the "account did not name a user id" path), it happens to every cancel.

**Expected vs actual**
The create answer returns `"id":900000001`, so a cancel without a venue id should be `DELETE /api/v4/delivery/usdt/orders/900000001`. Actual: `/api/v4/delivery/usdt/orders/t-O-1`.

**Test**
`A_dated_order_cancelled_before_its_stream_acknowledgement_is_named_by_the_id_the_venue_returned` in `tests/Bytex.Adapters.Tests/Gate/GateExecutionClientTests.cs`. It submits a delivery limit order, then cancels with no venue id before any stream message.

```text
Assert.Equal() Failure: Strings differ
                                     ↓ (pos 29)
Expected: "/api/v4/delivery/usdt/orders/900000001"
Actual:   "/api/v4/delivery/usdt/orders/t-O-1"
                                     ↑ (pos 29)
```

Related but different: #3859 (status-report identity checks), #4710 (delivery modify reject strategy id).

### PR

## What and why

Gate's delivery API names an order in the path only by the id the create call returned. It takes no `t-` text id, while the perpetual market does. `GateFuturesExecutionClient`, which the delivery client inherits, dropped the create answer. So until the private stream acknowledged an order, a cancel or status query fell back to the text id and named nothing on the dated market.

The client now keeps the `id` from the create answer, per client order id, and `OrderPath` prefers it over the text id. A venue id passed on the command still wins. The entry is dropped when the stream reports the order finished.

Closes #ISSUE

## Tests

`A_dated_order_cancelled_before_its_stream_acknowledgement_is_named_by_the_id_the_venue_returned` in `tests/Bytex.Adapters.Tests/Gate/GateExecutionClientTests.cs` fails on main (DELETE goes to `/orders/t-O-1`) and passes with the fix. The full `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
