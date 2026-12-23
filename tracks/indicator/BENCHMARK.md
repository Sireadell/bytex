# Indicator track benchmark: Choppiness Index (CHOP)

Surveyed 23 Dec 2026 against upstream main 0cc833d. Read-only GitHub search plus `git fetch origin pull/N/head`.

## Field

- **CHOP PRs:** 16 found by search (`choppiness` / `CHOP`), 15 open, 1 closed (#674).
- **Shortlisted CHOP entries (6):** #142 (killdabeat91, 14 Dec), #264 (nadir-belarbi, 14 Dec), #2178 (defawang299-cmd, 17 Dec), #2202 (Sobarkemat, 17 Dec), **#3229 (Sireadell, 21 Dec)**, #3289 (milanicode, 22 Dec).
- **Open, not shortlisted (9):** #2316, #2352, #2747, #3230, #3468, #3507, #3527, #3709, #3766. Of these I opened #2316, #2747 and #3468. #3468 (22 Dec) is the only entry I read that documents readings above 100. It is later than #3229 and not shortlisted.
- **Whole track:** shortlisted entries per other indicator, found by title search: Williams %R 8, Stoch RSI 6, TRIX 9, KAMA 9, TEMA 8, CMF 7, Vortex 7. That is about 60 shortlisted entries for **4 paid places across all 8 indicators**.
- **Tie rule:** on the same indicator the earlier PR wins. #142 and #264 are a week earlier than #3229, so #3229 has to be clearly better, not equal.

## Published criteria (from .github/hackathon/issues/choppiness.md, README.md, CONTRIBUTING.md)

1. Formula `100 × log10(sum(TR) / (HH − LL)) / log10(period)`, period at least 2. True range uses the previous close, and the first input uses high − low.
2. Document the behaviour when the whole price range is zero.
3. Class under `src/Bytex.Indicators/`, factory key `CHOP`, decimal outputs, and the `HasInputs` / `IsInitialized` / `Reset()` conventions.
4. A numerical test with an **independently derived expectation**, covering both starter cases: (2,1,2),(3,2,3) gives 0, and (2,0,1)×2 gives 100.
5. One guide row naming the factory key, class, parameters and outputs, plus the warm-up and special-case convention. "Documentation quality counts toward paid places."
6. From CONTRIBUTING.md: expected values derived independently (by hand or from a plain reference inside the test project); the public API surface file kept in step; no `double` on money; determinism.

## Rubric (100 points)

| # | Criterion | Pts |
|---|---|---:|
| A | Spec compliance: formula, first-input TR, period ≥ 2, factory `CHOP`, conventions | 15 |
| B | Edge cases handled **and stated correctly**: zero range (both 0/0 and a gap into a flat window), readings above 100 after a gap, warm-up, raw/quote/trade input, inverted bar | 15 |
| C | Independence of expectations: hand tables, an external high-precision reference, a from-scratch reference in the test project | 15 |
| D | Coverage: both starter cases asserted, gaps, evictions, Reset forgetting the previous close, long series, streaming vs fields, factory defaults and parameters, the contract `IsInitialized` row | 15 |
| E | Numerical quality: decimal logarithm, exact end points, exactness after a large value leaves the window | 10 |
| F | Guide row and explanatory docs: key, defaults, warm-up, special cases, **accuracy of the stated range** | 15 |
| G | Repo fit: style, minimal public surface, `api/*.txt`, CHANGELOG, tests through the public API | 10 |
| H | Scope discipline: one change, no unrelated edits | 5 |

## Scores

| Entry | A | B | C | D | E | F | G | H | Total | Notes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| #142 (14 Dec) | 13 | 7 | 9 | 10 | 9 | 11 | 7 | 5 | **71** | Public `DecimalMath.Log10` with tests against published log tables. Good guide section. **Does not test the two starter bar sets** (it uses other bars). Refuses raw, quote and trade input, unlike ATR, its nearest relative. Zero range is 100. Claims 0–100, and a test asserts the series stays in 0–100. No CHANGELOG. |
| #264 (14 Dec) | 14 | 6 | 10 | 10 | 3 | 8 | 7 | 5 | **63** | Both starter cases, a ratio-2 = 50 case, a naive reference. Double logarithm. Zero range 100. Claims 0–100. No CHANGELOG. |
| #2178 (17 Dec) | 15 | 7 | 12 | 13 | 9 | 10 | 7 | 5 | **78** | Public decimal Log10 with tests, `Reference.Choppiness` (double), starter vectors, gap table, raw values, eviction, a Reset test with a stale close of 1000, guide section. Zero range 100. Claims 0–100. No CHANGELOG. |
| #2202 (17 Dec) | 15 | 6 | 12 | 11 | 9 | 7 | 7 | 3 | **70** | Public decimal Log10, 40-digit hand values, and an `ind.chop` document node declared as 0–100, which is wrong after a gap. Zero range 100. One-line guide row. No CHANGELOG. |
| #3289 (22 Dec) | 15 | 8 | 13 | 13 | 10 | 9 | 10 | 5 | **83** | Internal decimal `Ln`, exact end points, an 18-place big-integer hand table with gap and eviction, a double from-scratch reference, raw values, a stale-close Reset test, CHANGELOG, a row with period ≥ 2 and warm-up. Zero range 100. Claims "0 (trending) to 100 (choppy)". Later than #3229. |
| **#3229 before** (21 Dec) | 13 | 6 | 10 | 8 | 3 | 6 | 8 | 5 | **59** | Double logarithm. Starter cases with a tolerance, not exact. Gap table, 200-bar from-scratch test, flat window reads 50. The Reset test cannot detect a leaked previous close. No factory default or parameter rows, no contract row. The guide row names "Choppiness", not the key `CHOP`, and claims 0 to 100. |
| **#3229 after** (this branch) | 15 | 15 | 15 | 15 | 10 | 14 | 10 | 5 | **99** | See below. |

These are my scores against the rubric above, not the judges'. The organisers publish no point scheme.

## The bar: what #3229 must have to beat #3289, #2178 and #142

1. A decimal logarithm, so both starter cases are asserted **exactly** (`Assert.Equal(0m)`, `Assert.Equal(100m)`), plus an exact mid-scale case. ✔
2. Expectations from a reference that shares no code: exact rational ratios with 60-digit logarithms (`chop_reference.py`), quoted to 28 digits and checked to 1e-24. Also a from-scratch `Reference.Choppiness` in the test project. ✔
3. A correct statement of the range: the index is never below 0 (when closes lie within their bars), is 100 at ratio = period, and **goes above 100 after a gap into the window**, unclamped. Tested by a hand table ending at 111.39 and a gap reading 652.36. No shortlisted rival states or tests this, and #142, #2178, #2202 and #3289 document 0–100. ✔
4. A zero-range convention that is reasoned and tested for both of its cases: 0/0, and a gap into a flat window, where the ratio is unbounded and "100 is the limit" does not hold. 50 matches the repo's own `Stochastics` neutral value and the sibling specs (StochRSI 50, Williams %R −50). A test shows that the next bar with a range is measured again. ✔
5. Reset proven to forget the previous close (a stale close of 1000), and warm-up checked bar by bar. ✔
6. The long series: the shared 40-bar series at 28 digits, periods 2–40 against the reference, and a 500-bar walk with gaps. ✔
7. Factory wiring: the defaults row, the parameter row, the invalid-field row, the contract `IsInitialized` row, case-insensitive lookup, and a period of 1 refused through the factory. ✔
8. Exactness after a 1e27 true range leaves the window (the sum needs more digits than a decimal has while it is in). ✔
9. Raw values, trades, quotes and flat bars are the same input (the ATR convention). An inverted bar is refused before any state changes. ✔
10. A guide row naming `CHOP`, the class, the default and minimum period, the outputs, warm-up and zero range, linked to a section that explains the scale, the above-100 case, the zero-range convention (including that 50 is not proof of a flat window), single prices and the exact end points. ✔
11. CHANGELOG entry, no new public API (the logarithm is `internal`, the flat value is `private`), `api/Bytex.Indicators.txt` unchanged from the PR, and one change only. ✔

Considered and left out: an `ind.chop` strategy-document node, as #2202 has. It touches `Bytex.Documents` and its catalog counts, which is outside "one change: the indicator". A future PR could add it with an unbounded or ≥ 0 port range rather than #2202's 0–100.

## Where #3229 stands across the whole track

Across all eight indicators, the strongest entries I opened (TEMA #2367 with a document node and exact rational checks, Vortex #346, TRIX #373, Williams %R #22 and #1177, Stoch RSI #114) share one pattern: a reference in `Support/Reference.cs`, factory and contract rows, and a guide row. The upgraded #3229 has all of that. On top, it has the 60-digit external reference, the exact decimal end points, and a documented, tested property that its same-indicator rivals get wrong. I did not score the other seven indicators' entries in depth, so I can't claim a rank among the 4 paid places, only that #3229 now clears the visible bar.
