# ENTRY: PR #3229 update (Choppiness Index)

- **PR:** https://github.com/BYTEX-TRADE/bytex/pull/3229 (keep it open, do not open a new PR: the first PR is the claim)
- **Branch:** `indicator-choppiness` on github.com/Sireadell/bytex
- **Current head on GitHub:** 26d759a
- **New head after push:** 2a43951 (two new commits on top, so the push is a plain fast-forward: no rebase, no force)
  - ccb9051 Take CHOP's logarithms in decimal and document readings above 100
  - 2a43951 Test CHOP against independent references
- **Merge with main 0cc833d:** clean (checked with `git merge-tree`), so no merge commit is needed.
- **Title (unchanged):** `Add Choppiness Index indicator (CHOP)`

## New PR body (paste over the old one)

```markdown
## What and why

Adds the Choppiness Index to `Bytex.Indicators` as `ChoppinessIndex` (in `Volatility.cs`, next to ATR), registered in `BuiltinIndicatorFactory` as `CHOP` with a `period` parameter (default 14, at least 2). Starter issue: `.github/hackathon/issues/choppiness.md`.

`Value = 100 × log10(sum of true ranges / (highest high − lowest low)) / log10(period)` over the last `period` bars. The first input's true range is its high − low. Every later one uses the previous close, even a close that belongs to a bar that has already left the window.

**Conventions**

| Case | Behaviour |
|---|---|
| Warm-up | `Value` is 0 and `IsInitialized` is false until `period` bars have arrived. `HasInputs` is set by the first input. |
| Period | Below 2 is refused (`ArgumentOutOfRangeException`, `period`), because `log10(1)` is 0. |
| Range of the scale | Never below 0 when closes lie within their bars: consecutive true ranges meet at the close between them, so the ratio is at least 1. 100 when the ratio equals the period. **Above 100** only when the oldest bar in the window gapped away from the close before it. That close is outside the window's range, and its gap is still travel. Not clamped: at period 2, a close of 100 followed by two bars of 10/9 reads about 652. |
| Zero range | Highest high = lowest low reads **50**. The ratio has no value there: it is 0/0 if nothing moved, and unbounded if the window's first bar gapped in. 50 is the neutral midpoint that `Stochastics` also gives a flat window, so a rule testing either threshold sees a dead market as neither trending nor choppy. The indicator stays initialized, and the next window with a range is measured normally. |
| Single prices | `UpdateRaw`, quotes and trades are bars with high = low = close, as in ATR. |
| Inverted bar | High below low is refused before any state changes. |
| Precision | Logarithms are taken in `decimal` (an internal `DecimalMath.Ln`, so no new public API). A ratio of 1 is exactly 0, a ratio equal to the period exactly 100, and the digits do not depend on the platform's floating-point library. |

Docs: one row in `docs/concepts/indicators.md` naming `CHOP`, the class, default and minimum period, outputs, warm-up and zero range. It links to a short "Choppiness: travel against range" section covering the scale, the above-100 case, the zero-range convention (including that a reading of 50 does not prove a flat window), single prices and exactness. CHANGELOG entry under Indicators. `api/Bytex.Indicators.txt` adds only `ChoppinessIndex`.

## Tests

`tests/Bytex.Indicators.Tests/ChoppinessIndexTests.cs` (27 tests). Expectations never come from the code under test:

- **Starter cases, exact:** (2,1,2),(3,2,3) → `Assert.Equal(0m)`; (2,0,1)×2 → `Assert.Equal(100m)`. Also ratio 2 at period 4 → 50.
- **Hand table** at period 3 with a gap up and two evictions. The true range, window sum, range and ratio for each bar are worked out in the comments. It ends at ratio 17/5, a reading of 111.39 (above 100).
- **60-digit reference:** the ratios are exact fractions, and the logarithms are computed outside the engine at 60 significant digits (Python `fractions` + `decimal`). They are quoted to 28 digits and checked to 1e-24, for the hand table, the gap case (652.356…), raw values, a gap into a flat window, and the whole shared 40-bar `Series.Bars` at period 14 (27 readings).
- **From-scratch reference:** `Reference.Choppiness` in `Support/Reference.cs` recomputes each window with the framework's double logarithm. It is checked on `Series.Bars` at periods 2, 3, 5, 14 and 40 and on a 500-bar walk with gaps at periods 2, 7 and 14.
- **Zero range:** both cases (nothing moved; a gap into a flat window), and recovery on the next bar.
- **Warm-up** bar by bar; **Reset** with a stale close of 1000 (it would read far above 100 if the close leaked); **exactness** after a 1e27 true range leaves the window; raw values; trades, quotes, raw values and flat bars give identical readings; `Update(bar)` equals `Update(high, low, close)`; inverted bars; periods 1, 0 and −14; the name; the factory (`CHOP`, case-insensitive, period passed, period 1 refused).
- **Shared suites:** CHOP rows in `BuiltinIndicatorFactoryTests` (documented names, defaults, string parameters), `IndicatorContractTests` (`IsInitialized` flips on bar 5 at period 5, plus the all-indicator contract theories) and `IndicatorBoundaryTests` (invalid explicit field).

A mutation check (put the double `Math.Log10` back) makes 6 of the 27 CHOP tests fail, so the decimal precision is under test.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally: `dotnet test tests/Bytex.Indicators.Tests/Bytex.Indicators.Tests.csproj` 547/547; `PublicSurfaceTests` in `Bytex.Cli.Tests` 22/22
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching): not touched
- [x] No `double`/`float` arithmetic on prices, quantities or balances: the index itself no longer uses `double`
- [x] Public contract or architectural change has a note under `docs/design/`: not applicable, one new indicator and no change to a contract
- [x] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`: none added

🤖 Generated with [Claude Code](https://claude.com/claude-code)
```
