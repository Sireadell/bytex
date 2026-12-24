# 1 more ByteX bug ready to post (round 45, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 24). Impact: LOW-MEDIUM.

---

## okx-cancel-all-trade-mode

Branch: https://github.com/Sireadell/bytex/tree/sireadell-okx-cancel-all-trade-mode

### Issue

TITLE: OKX cancel-all also cancels orders of another trade mode on the same instrument (spot-margin on a cash client, isolated on a cross client)

**What happens**

`OkxExecutionClient.CancelAllOrdersAsync` (src/Bytex.Adapters.Okx/OkxExecutionClient.cs:803 on 1aa9c57) reads the open orders through `GenerateOrderStatusReportsAsync` and batch-cancels every row for the instrument. That report loop (line 903) keeps every row whatever its `tdMode`.

An OKX unified account can work orders of several trade modes on one instrument: `cash` and spot-margin `cross`/`isolated` on `BTC-USDT`, `cross` and `isolated` on `BTC-USDT-SWAP`. The client trades one mode only (`TradeMode`: `cash` on spot, the configured margin mode on derivatives), and the position reports already treat the other mode as someone else's (line 990, `mgnMode != TradeMode` is skipped; test `Cross_margin_reconciliation_excludes_isolated_legs`).

So a cross-margin swap node that runs cancel-all (on stop, halt, or a strategy's cancel-all) also cancels the limit exits working a hand-managed isolated position on the same contract. A cash spot node does the same to spot-margin orders.

**Expected:** only orders in the client's own trade mode are cancelled. **Actual:** every open order on the instrument is cancelled.

**Test:** `OkxExecutionClientTests.Cancelling_everything_leaves_orders_of_another_trade_mode_working` (tests/Bytex.Adapters.Tests/Okx/OkxExecutionClientTests.cs). Two open orders on one instrument, one in the client's mode and one in another; only the first should reach `cancel-batch-orders`.

```text
Failed ...Cancelling_everything_leaves_orders_of_another_trade_mode_working(type: Spot, ours: "cash", other: "cross")
   Assert.Single() Failure: The collection contained 2 items
Collection: [{"instId":"BTC-USDT","clOrdId":"Mine1"}, {"instId":"BTC-USDT","clOrdId":"Other1"}]
Failed ...Cancelling_everything_leaves_orders_of_another_trade_mode_working(type: Swap, ours: "cross", other: "isolated")
   Assert.Single() Failure: The collection contained 2 items
Collection: [{"instId":"BTC-USDT-SWAP","clOrdId":"Mine1"}, {"instId":"BTC-USDT-SWAP","clOrdId":"Other1"}]
```

Related but different: #599/#600 (positions of another margin mode, fixed), #3006 (Binance cancel-all reaching other strategies), #3680 (cancel-all routed to the first client).

### PR

## What and why

`GenerateOrderStatusReportsAsync` now skips order rows whose `tdMode` is not the client's own trade mode, the same rule the position reports already apply to `mgnMode`. `CancelAllOrdersAsync` builds its batch from that list, so before this change a cash spot client cancelled spot-margin orders and a cross swap client cancelled isolated orders on the same instrument. A row without a `tdMode` is still kept.

Closes #ISSUE

## Tests

`OkxExecutionClientTests.Cancelling_everything_leaves_orders_of_another_trade_mode_working` (spot cash vs cross, swap cross vs isolated) fails without the fix: both orders reach `cancel-batch-orders`. It passes with the fix, and so does the rest of `Bytex.Adapters.Tests` (2511 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

