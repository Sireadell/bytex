# Seven bugs to post, in this order

## 1. S3 requests to an international domain endpoint are signed for a host name that is never sent

Branch: Sireadell:sireadell-s3-idn-host-signature (2b59ebc), one commit on upstream main 3019939.
PR title: Sign S3 requests with the punycode host name that is sent

`SigV4` builds the signed `host` header from `uri.Host` (`src/Bytex.Persistence.S3/SigV4.cs:66` on main 3019939). For an endpoint with a non-ASCII name, such as `https://bücher.example`, `uri.Host` is the Unicode form. `HttpClient` sends the punycode form, `xn--bcher-kva.example`, in the `Host` header.

So the store signs one host and sends another. Any S3-compatible server that checks the signature recomputes it over the host it received and rejects every request with `SignatureDoesNotMatch`.

**Expected**: the request to `https://bücher.example` is signed exactly as the request to `https://xn--bcher-kva.example`, since that is what goes on the wire.
**Actual**: the two signatures differ.

## Test

`An_international_endpoint_is_signed_under_the_host_name_that_is_sent` in `SigV4HostTests` signs the same request for both spellings of the host with fixed credentials and a fixed time. On main:

```text
Assert.Equal() Failure: Strings differ
Expected: ..."amz-date, Signature=d8449f68e2bd505d86aeb"...
Actual:   ..."amz-date, Signature=95b6df9dacff23d0c5bf9"...
```

`Uri.IdnHost` gives the name that is sent.

## 2. S3ObjectStore builds a default endpoint that does not exist for the China regions

Branch: Sireadell:sireadell-s3-china-region-endpoint (6d763c2), one commit on upstream main 3019939.
PR title: Use the China DNS suffix for default S3 endpoints in cn- regions

With no `Endpoint` configured, `S3ObjectStore` builds `https://s3.{Region}.amazonaws.com` (`src/Bytex.Persistence.S3/S3ObjectStore.cs:99` on main 3019939). The AWS China regions, `cn-north-1` and `cn-northwest-1`, are served under their own DNS suffix, `amazonaws.com.cn`. So a store configured for either region sends every request to a host that does not resolve.

**Expected**: `s3.cn-north-1.amazonaws.com.cn`, with the bucket in the host for virtual hosted style.
**Actual**: `s3.cn-north-1.amazonaws.com`.

## Test

Theory `The_default_endpoint_uses_the_dns_suffix_of_the_region` in `S3BoundaryTests` reads the address of the first request for four cases (one other region as a control). On main the three China cases fail:

```text
(region: "cn-north-1", bucket: "two.parts")
Expected: ···"n-north-1.amazonaws.com.cn/two.parts/test"
Actual:   ···"3.cn-north-1.amazonaws.com/two.parts/test"
(region: "cn-north-1", bucket: "one")
Expected: ···"//one.s3.cn-north-1.amazonaws.com.cn/test"
Actual:   ···"ps://one.s3.cn-north-1.amazonaws.com/test"
(region: "cn-northwest-1", bucket: "one")
Expected: ···"e.s3.cn-northwest-1.amazonaws.com.cn/test"
Actual:   ···"/one.s3.cn-northwest-1.amazonaws.com/test"
```

## 3. verify-keys reports a Gate or Bitget key with no IP allow list field as unrestricted

Branch: Sireadell:sireadell-key-allow-list-unknown (406bdde), one commit on upstream main 3019939.
PR title: Report a missing Gate or Bitget IP allow list as unknown

`bytex verify-keys` now reports a key's IP restriction as unknown when the venue's key record has no usable allow list field. Bybit, KuCoin and OKX go through `AddAddressCheck` for this (`src/Bytex.Cli/KeyCommands.cs:540` on main 3019939).

Bitget and Gate still read the field straight through `IpList` (`KeyCommands.cs:687` for `ips`, `:767` for `ip_whitelist`). When the field is missing, `IpList` returns an empty string, so the report says `ipRestricted: false` with the warning "no IP restriction; restrict the key to this machine". That states something nobody checked: the key may well be restricted.

**Expected**: `ipRestricted` is null and the check reads "IP restrictions unavailable.", as for the other three venues.
**Actual**: `ipRestricted` is false.

## Test

`Gate_missing_allow_list_is_unknown_not_unrestricted` and `Bitget_missing_allow_list_is_unknown_not_unrestricted` in `BatchTwoKeyReportTests` answer the key lookup with a record that has no allow list field. On main:

```text
Assert.Null() Failure: Value of type 'Nullable<bool>' has a value
Expected: null
Actual:   False
```

Related but different: #136 (JSON array allow lists), #4408 and #4834 (wildcards and padding), #4952 (a key record that is not an object).

## 4. Bybit order history leaves out cancelled, rejected and deactivated orders

Branch: Sireadell:sireadell-bybit-closed-order-history (8874dca), one commit on upstream main 3019939.
PR title: Include cancelled, rejected and deactivated orders in Bybit order history

Since 3 December 2026, Bybit's `GET /v5/order/history` no longer returns Cancelled, Rejected or Deactivated orders unless `orderStatus` names them. When it does name them, the venue returns those orders for the past 24 hours (Bybit V5 changelog, "Get Order History", and the endpoint's reference page).

`BybitExecutionClient.GenerateOrderStatusReportsAsync` with `openOnly: false` reads `/v5/order/history` without `orderStatus` (`src/Bytex.Adapters.Bybit/BybitExecutionClient.cs:683` on main 3019939). So an order that was cancelled or rejected inside the report window is missing from the reports. Reconciliation after a restart then never learns that an order it still holds as open was cancelled on the venue.

**Expected**: an order cancelled inside the window is reported as Canceled.
**Actual**: only the filled order comes back.

## Test

`Order_history_includes_the_cancelled_orders_the_venue_returns_only_when_asked` in `BybitExecutionClientTests` serves history the way the venue now does: one filled order without `orderStatus`, and one cancelled order only when `orderStatus` asks for it. On main:

```text
Assert.Equal() Failure: Values differ
Expected: 2
Actual:   1
```

Related but different: #4243 (open orders left out when `openOnly` is false) and #1940 (single order lookup).

## 5. Hyperliquid stops connecting when a leverage call gets no usable answer

Branch: Sireadell:sireadell-hyperliquid-leverage-transport (4fbc896), one commit on upstream main 3019939.
PR title: fix(hyperliquid): keep connecting when a leverage call gets no usable answer

On connect, `HyperliquidExecutionClient` sets the configured leverage on every contract (`ApplyLeverageAsync`, called at `src/Bytex.Adapters.Hyperliquid/HyperliquidExecutionClient.cs:124` on main 3019939). Each call catches only `HyperliquidApiException` (`:334`), the venue's own refusal.

Anything else escapes and ends the connect: a dropped connection (`HttpRequestException`), a request that timed out on its own, or an answer that is not JSON, such as a proxy's HTML error page (`JsonException`). One bad answer for one contract leaves the whole client disconnected, and the contracts after it are not set either.

**Expected**: the failure is logged as "not confirmed", the remaining contracts are still set, and the client connects, as it does when the venue refuses.
**Actual**: `ConnectAsync` throws.

## Test

`A_leverage_call_the_network_drops_does_not_stop_the_client_connecting` and `A_leverage_answer_that_is_not_json_does_not_stop_the_client_connecting` in `HyperliquidExecutionClientTests`. On main:

```text
System.Net.Http.HttpRequestException : An error occurred while sending the request.
---- System.Net.Http.HttpIOException : The response ended prematurely. (ResponseEnded)

System.Text.Json.JsonReaderException : '<' is an invalid start of a value.
```

Related but different: #6988 changes what is reported after a refusal, not these failures.

## 6. A leverage or account state request that times out fails the whole connect on most venues

Branch: Sireadell:sireadell-connect-timeouts (ab8dce1), one commit on upstream main 3019939.
PR title: Keep connecting when a leverage or account state request times out

When a venue is slow, `HttpClient` ends the request with a `TaskCanceledException`. The connect code of most execution clients logs a failed leverage or account state request and carries on, but its filter is `catch (Exception e) when (e is not OperationCanceledException)`. A timeout is an `OperationCanceledException`, so it passes straight through and fails the connect, although the caller never cancelled anything.

This is in the account state step of Binance, Bitget, Bybit, Gate, Hyperliquid, Kraken, Kraken futures, KuCoin, KuCoin futures and OKX, in the leverage step of Binance, Bitget, Bybit, Gate, Kraken and OKX, and in Binance's margin bracket request (for example the account state handlers at `src/Bytex.Adapters.Bybit/BybitExecutionClient.cs:375` and `src/Bytex.Adapters.Hyperliquid/HyperliquidExecutionClient.cs:293` on main 3019939). A margin bracket timeout also loses the instrument list.

**Expected**: a timeout is logged like any other failed request, and only the caller's own cancellation stops the connect.
**Actual**: the connect throws `TaskCanceledException`.

## Test

`An_account_state_request_that_times_out_does_not_abort_the_connect` (a theory over those 10 clients) in `AccountStateTimeoutTests`, and `A_leverage_request_that_times_out_does_not_abort_the_connect` for Binance, Bitget, Bybit, Gate, Kraken and OKX, plus `A_margin_bracket_request_that_times_out_does_not_lose_the_instrument_list`. The handler throws `TaskCanceledException("synthetic transport timeout")` while the connect's own token is not cancelled. On main all 17 cases fail with that exception. The tests that cancel the connect itself pass before and after the fix.

Related but different: #3696 (a cancel request that times out) and #2458 (venue family lookup that times out).

## 7. Binance futures returns no trades for a history request of an hour or more

Branch: Sireadell:sireadell-binance-futures-trade-window (1ce51c9), one commit on upstream main 3019939.
PR title: fix(binance): split futures trade windows of an hour or more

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

