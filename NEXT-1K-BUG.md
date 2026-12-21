# 1 more ByteX bug ready to post (round 21, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 21). Held back: hedged-rollover (extends Sireadell's own #984 hedging-legs pattern).

---

## grid-exit-postonly

Branch: https://github.com/Sireadell/bytex/tree/sireadell-grid-exit-postonly

### Issue

TITLE: act.grid drops a level and leaves its bought base unsold when the post-only exit target is already through the market

**What happens**

When an `act.grid` entry fills on a bar that closes beyond the level's take-profit price, the node sends the exit as post-only (`postOnly` defaults to true). The exit's limit would cross the book, so the venue refuses it. `Work` then treats the refused exit like a refused entry and removes the level. The base that the level bought is never sold. That level stops working the range, and the strategy keeps an open position that the grid no longer manages.

**Where (1aa9c57)**

- `src/Bytex.Documents/Catalog/Types/ActionNodes.cs:1022-1024`: the exit is sent with `postOnly: P.Bool("postOnly", true)` and nothing checks whether the target is already through the market.
- `ActionNodes.cs:1042`: `level.Exit.PendingRejected` removes the level.

**Expected vs actual**

Setup: levels 49,000 / 49,500 / 50,000 / 50,500 / 51,000 at 0.01 each, 0.5% per grid, market at 50,250. One bar dips to 49,900 and closes at 50,300. The 50,000 buy fills. Its target is 50,000 x 1.005 = 50,250, and the 50,300 bid is above it.
- Expected: the exit takes the profit at 50,250 or better, the round trip counts, and the level re-arms at 50,000.
- Actual: the exit is rejected ("post-only order would have crossed the book"), level 3 leaves the grid, and the 0.01 BTC stays open with no exit.

**Test**

`GridNodeTests.A_post_only_level_whose_target_the_market_is_already_past_still_takes_the_profit` in `tests/Bytex.Documents.Tests/GridNodeTests.cs`

```text
Failed Bytex.Documents.Tests.GridNodeTests.A_post_only_level_whose_target_the_market_is_already_past_still_takes_the_profit [400 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Rejected
```

Related but different: the run report in #2738 notes many post-only rejections from act.grid re-arming entries after the range moved. This issue is about the take-profit exit of a level whose entry has already filled, which leaves the bought base unsold.

### PR

## What and why

`act.grid` sent every take-profit exit post-only. When an entry filled on a bar that closed beyond the level's target, the venue refused the exit for crossing. The level then left the grid, and the base it had bought was never sold. Now the exit drops post-only only when the market is already past its target. In that case it is sent as a plain limit at the target and takes the profit there or better. Exits that would rest still go post-only.

Closes #ISSUE

## Tests

`GridNodeTests.A_post_only_level_whose_target_the_market_is_already_past_still_takes_the_profit`: a post-only grid whose 50,000 level fills on a bar that closes at 50,300, above its 50,250 target. Without the fix, the exit is `Rejected` and the position stays open. With the fix, the exit fills and the level counts one round trip. The other grid tests now set `postOnly` through the same document helper and pass unchanged.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
