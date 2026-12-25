# 1 more ByteX bug ready to post (round 56, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 25). Impact: MEDIUM. Caveats: rests on Kraken's AmendOrder docs (post_only defaults to false on amends), not a live test; Sireadell's #847/#855 (simulator fills a post-only order as taker after an amend) is a similar symptom in a different component.

---

## kraken-spot-amend-post-only

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-spot-amend-post-only

### Issue

TITLE: Kraken spot: amending a post-only order's price never sends post_only, so the order can fill as a taker

`KrakenExecutionClient.ModifyOrderAsync` (src/Bytex.Adapters.Kraken/KrakenExecutionClient.cs:659-707 on 1aa9c57) builds the `AmendOrder` form from `txid`/`cl_ord_id`, `order_qty`, `limit_price` and `trigger_price`. It never sends `post_only`, even when the cached order is post-only (it was placed with `oflags=post`).

Kraken's AmendOrder reference says `post_only` is "an optional flag for `limit_price` amends. If `true`, the limit price change will be rejected if the order cannot be posted passively in the book." The default is `false`. The amends guide says the flag exists to stop clients from taking liquidity by accident. So when a strategy moves a resting post-only bid up to or past the best ask, the venue matches the amended order on arrival. The order fills as a taker and pays taker fees, though the engine still treats it as maker-only.

Expected: a price amend of a post-only order sends `post_only=true`. Kraken then rejects the amend if it would cross, and the order stays on the book at its old price.
Actual: the form is `nonce, txid, limit_price`, with no `post_only`.

Test: `A_price_amend_of_a_post_only_order_asks_the_venue_to_keep_it_passive` in tests/Bytex.Adapters.Tests/Kraken/KrakenExecutionClientTests.cs. It places a post-only buy at 50000, amends the price to 51000 and reads the recorded AmendOrder form.

```text
Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.A_price_amend_of_a_post_only_order_asks_the_venue_to_keep_it_passive [31 ms]
  Error Message:
   Assert.Contains() Failure: Key not found in dictionary
Keys:      ["nonce", "txid", "limit_price"]
Not found: "post_only"
```

Related but different: #847 (simulator post-only after a quantity amend), #966 (Binance spot modify drops LIMIT_MAKER), #3754 (Kraken amend stuck in PendingUpdate).

### PR

## What and why

`KrakenExecutionClient.ModifyOrderAsync` now sends `post_only=true` on a limit-price amend when the order being amended is post-only. Kraken's `AmendOrder` defaults `post_only` to false. Without the flag, a new limit price that crosses the book matches straight away, so a post-only order could fill as a taker after an amend. With it, Kraken rejects that amend and the order keeps resting. A quantity-only amend does not change because the venue documents the flag for limit-price changes only. Ordinary limit orders do not change either.

Closes #ISSUE

## Tests

- `A_price_amend_of_a_post_only_order_asks_the_venue_to_keep_it_passive` fails without the fix: the AmendOrder form has no `post_only`.
- `A_price_amend_of_an_ordinary_limit_order_sends_no_post_only_flag` checks that a plain limit amend does not send the flag.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
