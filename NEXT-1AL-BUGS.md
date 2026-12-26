# 2 more ByteX bugs ready to post (round 63, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 26). Both rest on the venues' published docs; neither was tried with a live key.

- kraken-spot-cl-ord-id-format: HIGH. Every Kraken spot order goes out with a client id Kraken's AddOrder refuses (27 chars, not a UUID; limit is 18 chars or a UUID).
- bybit-book-depth: MEDIUM. A default (depth 0) Bybit book gets only 50 levels, and anything over 200 is capped at 200, though Bybit publishes 1000.

---

## kraken-spot-cl-ord-id-format

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-spot-cl-ord-id-format

### Issue

TITLE: Kraken spot: every engine-generated client order id goes out as a cl_ord_id the venue refuses (over 18 characters, not a UUID)

**What happens**

`KrakenExecutionClient` sends the engine's `ClientOrderId` as `cl_ord_id` unchanged on AddOrder (`src/Bytex.Adapters.Kraken/KrakenExecutionClient.cs:601`), AmendOrder (`:684`) and CancelOrder (`:726`).

Kraken's published AddOrder contract accepts `cl_ord_id` in only three shapes:
- a long UUID (32 hex characters with 4 dashes)
- a short UUID (32 hex characters, no dashes)
- free ASCII text of at most 18 characters

The engine's ids are `O-{yyyyMMdd-HHmmss}-{host}-{strategy}-{n}`, for example `O-20231114-221320-001-001-1`. That is 27 characters, and at least 22 even with one-character tags and `UseHyphensInClientOrderIds = false`. No generated id fits any of the three shapes, so every spot order a strategy places on Kraken is sent with an id the venue refuses. `docs/integrations/kraken.md` (around line 487) already notes there "may be a length or character limit that has to be enforced before an order is sent".

**Expected:** an id longer than 18 characters goes out in an accepted shape, and the venue's echo of it (executions stream, order reports) maps back to the engine order.
**Actual:** the 27-character engine id is sent as it is.

**Test:** `A_spot_order_with_an_engine_id_longer_than_18_characters_sends_a_cl_ord_id_the_venue_accepts` in `tests/Bytex.Adapters.Tests/Kraken/KrakenExecutionClientTests.cs`

```text
  Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.A_spot_order_with_an_engine_id_longer_than_18_characters_sends_a_cl_ord_id_the_venue_accepts [523 ms]
  Error Message:
   cl_ord_id 'O-20231114-221320-001-001-1' (27 characters) is none of the venue's three formats
```

Related but different: #1105 (a cancel without a venue order id puts the client id in txid; a different defect, and its PR #1111 edits the same CancelOrder line, so the two may need a rebase), #3402 (retried placements reuse the same client id).

### PR

## What and why

Kraken's AddOrder accepts `cl_ord_id` only as a long UUID, a short UUID (32 hex) or free ASCII text of at most 18 characters. Every id the engine generates is longer than 18 characters and is not a UUID. Before this change the spot client sent it unchanged, so every spot order went out with an id the venue refuses.

- `KrakenSpot.ClOrdId` sends an id that already fits the free-text shape unchanged. Anything longer goes out as a short UUID: the first 16 bytes of a SHA-256 of the engine id, in hex. A hash rather than a counter, so the same id comes out after a restart.
- AddOrder, AmendOrder and CancelOrder (by client id) all use it.
- Executions and order status reports map the venue's `cl_ord_id` back to the engine id. The mapping is remembered in memory and, after a restart, rebuilt by recomputing it for the cached Kraken orders (the same approach the Hyperliquid client uses for `cloid`).
- The note in `docs/integrations/kraken.md` now describes this.

Closes #ISSUE

## Tests

- New: `A_spot_order_with_an_engine_id_longer_than_18_characters_sends_a_cl_ord_id_the_venue_accepts`. It fails without the fix: `cl_ord_id 'O-20231114-221320-001-001-1' (27 characters) is none of the venue's three formats`.
- New: `An_execution_naming_the_sent_cl_ord_id_is_reported_against_the_engine_order`. It fails if the reverse mapping is removed from `HandleExecution`.
- Three existing tests that asserted the raw engine id in `cl_ord_id` now assert `KrakenSpot.ClOrdId(order.ClientOrderId)`.
- `dotnet test tests/Bytex.Adapters.Tests`: 2511 passed, 5 skipped, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`


---

## bybit-book-depth

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bybit-book-depth

### Issue

TITLE: BybitDataClient serves a depth-0 book subscription with the shallowest book (50 levels) and caps every request at 200, although Bybit publishes 1000

`BybitDataClient.BookDepth` (src/Bytex.Adapters.Bybit/BybitDataClient.cs:194-200 on 1aa9c57) picks the `orderbook.<depth>` topic for a `SubscribeOrderBookDeltas`:

```csharp
return requested <= 0 || requested <= small ? small : large;   // small 50 / large 200 (options 25 / 100)
```

Two effects:
- Depth 0 gets the shallowest book: `orderbook.50` (options `orderbook.25`). The engine documents zero as "asks the venue for as much as it will give" (`SandboxExecutionClientConfig.BookDepth`, src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:50), and the Bitget and OKX clients map 0 to their whole book. Zero is also the default of `RuntimeModule.SubscribeOrderBookDeltas` and the paper venue's book subscription, so on Bybit both get 50 levels.
- Any request above 200 gets `orderbook.200`. Bybit's v5 orderbook docs list depths 1, 50, 200 and 1000 for linear, inverse and spot (25 and 100 for options), so a 500- or 1000-level request is served 200 levels with no warning.

Expected (from Bybit's published depths): the shallowest published depth that covers the request, and the deepest when none does or when the request is 0. Linear/spot: 0 -> 1000, 300/500/1000 -> 1000, 200 -> 200, 25 -> 50. Option: 0 -> 100.

Impact (MEDIUM): the paper venue and strategies that ask for the default book on Bybit see only the top 50 levels, so a large order simulated against the book runs out of levels that the venue does have.

Test: `BybitDataClientTests.A_book_subscription_is_served_by_the_shallowest_published_depth_that_covers_it` (tests/Bytex.Adapters.Tests/Bybit/BybitDataClientTests.cs). On 1aa9c57:

```text
  Failed ...(type: Linear, requested: 0, expected: 1000)
Expected: "subscribe orderbook.1000.BTCUSDT"
Actual:   "subscribe orderbook.50.BTCUSDT"
  Failed ...(type: Linear, requested: 500, expected: 1000)
Expected: "subscribe orderbook.1000.BTCUSDT"
Actual:   "subscribe orderbook.200.BTCUSDT"
  Failed ...(type: Spot, requested: 300, expected: 1000)
Expected: "subscribe orderbook.1000.BTCUSDT"
Actual:   "subscribe orderbook.200.BTCUSDT"
  Failed ...(type: Option, requested: 0, expected: 100)
Expected: "subscribe orderbook.100.BTC-25JUN27-10600"···
Actual:   "subscribe orderbook.25.BTC-25JUN27-106000"···
Failed!  - Failed:     6, Passed:     2, Skipped:     0, Total:     8
```

Related but different: #312 (book unsubscribes), #1355 (Binance futures snapshot limits), #5357 (Binance snapshot weight).

### PR

## What and why

Closes #ISSUE

`BybitDataClient.BookDepth` served a depth-0 book subscription with the shallowest topic (`orderbook.50`, `orderbook.25` on options) and capped every request at `orderbook.200`. Bybit publishes 1, 50, 200 and 1000 levels on linear, inverse and spot (25 and 100 on options), and the engine treats a depth of zero as "as much as the venue will give" (`SandboxExecutionClientConfig.BookDepth`). So the default book subscription, the paper venue's included, got 50 levels, and a 500- or 1000-level request got 200.

`BookDepth` now picks the shallowest published depth that covers the request, and the deepest when none does or when the request is 0. The 1000-level depth is a private constant in the client, so the public API does not change. The book unsubscribe now drops every depth the family publishes instead of only the two ends.

`Book_and_ticker_subscribers_release_their_own_topics` now names depth 50 for its book. That test is about releasing topics, and it relied on 0 meaning 50.

## Tests

`BybitDataClientTests.A_book_subscription_is_served_by_the_shallowest_published_depth_that_covers_it` subscribes one book per case and checks the topic sent: linear 0/500/1000/200/25, spot 0/300 and option 0. Six of its eight cases fail without the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
