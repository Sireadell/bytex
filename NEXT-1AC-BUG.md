# 1 more ByteX bug ready to post (round 46, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 24). Impact: MEDIUM. Caveat: a repo test comment says all-zero rows are dropped on purpose; the fix keeps that for assets the account never held.

---

## binance-spot-emptied-balance

Branch: https://github.com/Sireadell/bytex/tree/sireadell-binance-spot-emptied-balance

### Issue

TITLE: Binance spot: connect snapshot drops all-zero rows, so a restored account keeps an asset that was sold while the node was down

**What happens**

`BinanceExecutionClient.PublishAccountStateAsync` skips every `/api/v3/account` row with `free == 0 && locked == 0` (src/Bytex.Adapters.Binance/BinanceExecutionClient.cs:528 on 1aa9c57). With `loadState` and a cache database, `TradingRuntime` restores the account before the client connects, and `Portfolio.UpdateAccount` merges the snapshot into it (`Account.Apply` only overwrites the currencies the state lists). So an asset that went to zero while the node was down (sold by hand, withdrawn, another bot) is never mentioned and keeps its old balance. The engine then believes it holds coins the venue does not have: spot sell checks pass and the venue rejects, and equity is overstated.

**Expected vs actual**

The venue row says LTC `free 0`, `locked 0`, so the account's LTC total must be 0 after the connect snapshot. Actual: the restored 3 LTC stays. Dropping zero rows for assets the account never held (the existing `Connecting_publishes_the_rest_account_snapshot...` test) is still fine and unchanged.

**Test**

`BinanceExecutionStreamTests.The_rest_snapshot_zeroes_an_asset_a_restored_account_still_holds` (tests/Bytex.Adapters.Tests/Binance/BinanceExecutionStreamTests.cs): cache holds a BINANCE-SPOT cash account with 3 LTC, connect with the existing `SpotAccount` fixture (LTC 0/0), apply the published state.

```text
  Failed Bytex.Adapters.Tests.Binance.BinanceExecutionStreamTests.The_rest_snapshot_zeroes_an_asset_a_restored_account_still_holds [214 ms]
   Assert.Equal() Failure: Values differ
Expected: 0
Actual:   3
```

Related but different: #1016 (Hyperliquid reads the account only once), #2460 (journal misses connect balances).

### PR

## What and why

Closes #ISSUE

The Binance spot connect snapshot dropped every all-zero row from `/api/v3/account`. For an account restored from the cache that zero is the only report that an asset was sold or withdrawn while the node was down, so the old balance survived. The snapshot now keeps a zero row for any asset the cached account still holds at a non-zero total; zero rows for assets the account never held are still dropped, as before.

## Tests

`BinanceExecutionStreamTests.The_rest_snapshot_zeroes_an_asset_a_restored_account_still_holds`: a cached account with 3 LTC connects against a snapshot listing LTC 0/0. Without the fix LTC stays at 3; with it the total is 0. The existing test that drops an unheld all-zero LTC row still passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

