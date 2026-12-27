# 1 more ByteX bugs ready to post (round D27e, on Engine 1.0.1)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main 1aa9c57 (Engine 1.0.1). Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on 1aa9c57 on Dec 27, and each whole test project passes with the fix. Duplicate search (all upstream issue/PR titles plus GitHub search, 3+ keyword sets each) was clean on Dec 27.

Posting order: scale-out-dust. Same area as Sireadell's #3497 (act.ladder below minimum) but a different failure: here the scale-out goes through and strands a remainder no order can close; name #3497, #4799 and #586 as related.

---

## scale-out-dust

Branch: https://github.com/Sireadell/bytex/tree/sireadell-scale-out-dust

PR title: fix(documents): let act.scaleOut take a remainder below the minimum size

### Issue

TITLE: act.scaleOut can leave a remainder below MinQuantity, and then no order can close the position

### What happens

`ScaleOutNode.Evaluate` (`src/Bytex.Documents/Catalog/Types/ActionNodes.cs:1566`) sells `fraction`% of the position, rounded down to the size step. It never checks what is left. When the remainder is above zero but below `MinQuantity`, every later order that closes it (act.close, risk.exit's resized stop, a shutdown flatten) is under the minimum. `OrderPolicy.CheckQuantity` applies `MinQuantity` to closes too (`src/Bytex.Core/Engines/OrderPolicy.cs:662`, `:873-875`; only `MinNotional` is waived for closes), so each close is denied with `QUANTITY_LESS_THAN_MIN` and the position stays open.

### Expected vs actual

Spot BTCUSDT, size step 0.001, `MinQuantity` 0.010. Buy 0.020, then `act.scaleOut` with `fraction: 60`. 0.020 x 0.60 = 0.012, which leaves 0.020 - 0.012 = 0.008, under 0.010.

- Expected: the scale-out does not leave a remainder no order can close. When the remainder would be under the minimum, it sells the whole 0.020.
- Actual: it sells 0.012 and leaves 0.008. The later `act.close` for 0.008 is denied (`QUANTITY_LESS_THAN_MIN: 0.008 < 0.010`) and 0.008 BTC stays open until the end of the run.

### Test

`ScaleOutMinimumTests.A_scale_out_never_leaves_a_remainder_below_the_minimum_size` (added in the fix PR), on main:

```text
Failed Bytex.Documents.Tests.ScaleOutMinimumTests.A_scale_out_never_leaves_a_remainder_below_the_minimum_size [444 ms]
  Error Message:
   the scale-out sold 0.012 and left 0.008, below the minimum of 0.010
```

The orders on main: `0.020 Filled | 0.012 Filled | 0.008 Denied QUANTITY_LESS_THAN_MIN: 0.008 < 0.010`, open position 0.008.

Related but different: #3497 (act.ladder sends levels that are themselves below the minimum), #4799 (scaleOut done pulse when nothing is sent), #586 (scaleOut state across restart).

### PR

## What and why

`act.scaleOut` now checks the size it would leave behind. If the remainder is above zero but below the instrument's `MinQuantity`, it sells the whole position instead. Before, it left a remainder that every later close order was too small to carry, so `OrderPolicy` denied each one and the position stayed open.

Closes #ISSUE

## Tests

`ScaleOutMinimumTests.A_scale_out_never_leaves_a_remainder_below_the_minimum_size` buys 0.020 with a 0.010 minimum, scales out 60%, then closes. It fails on main (0.008 left, close denied) and passes with the fix. Bytex.Documents.Tests: 636 passed, 0 failed.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

