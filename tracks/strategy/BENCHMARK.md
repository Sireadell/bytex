# Community strategy track: benchmark

Measured 23 Dec 2026 against `BYTEX-TRADE/bytex` (upstream `main` = `0cc833d`, Engine 1.0.1) with read-only GitHub search.

## The field

| Search (pull requests) | Count |
| --- | ---: |
| `community in:title` | 524 |
| `examples/community` (anywhere) | 464 |
| `label:shortlisted community in:title` | **376**, from 270 different authors |
| `label:shortlisted strategy` | 427 |

15 places are paid at $50, so roughly the top 4 % of the shortlisted entries. Many strong late entries (#3385,
#3765, #3379 and others above #3300) are not shortlisted yet, so the shortlisted count will grow.

All 376 shortlisted bodies were scanned by keyword (`/tmp`-only digest, not committed):

| Feature mentioned in the PR body | Entries |
| --- | ---: |
| Synthetic sample catalog | 176 |
| Seed mentioned | 134 |
| C# / plugin | 67 |
| Sensitivity, sweep, batch or search | 59 |
| Binance Vision archive (real data with Binance's checksums) | 31 |
| Walk-forward, out-of-sample or holdout | 15 |

A spread sample of 47 bodies (every 8th by body length) and 20 fetched PRs were read. Most entries are an indicator
combination (EMA/ADX/RSI/Donchian/Bollinger/Supertrend/Ichimoku) on the 5,000-candle sample catalog, with one run,
no controls and no robustness evidence. The top tier is a small group that uses real data with checksums,
independent verifiers, holdouts and controls.

Idea overlap checked for the new entry: no PR body among the ~500 mentions CPPI, TIPP, portfolio insurance or a
cushion. Volatility targeting is taken (#2415, #2490, #3385, #3436). Round numbers are taken twice besides
Sireadell's #387 (#2198, #2535, both shortlisted). A regime-gated `act.grid` exists besides #388 (#2739, shortlisted).

## The five strongest rivals

| PR | Author | Entry | What it does well |
| --- | --- | --- | --- |
| #3342 (shortlisted) | Babyhex7 | Liquidity-gated book pressure, C#, L2 book on the BTCUSDT perpetual | Protocol written before the grid ran, parameters locked on 2024, run once on 2025 and a second holdout on 2026, both reported as losses. Free Tardis snapshots and Binance funding archives pinned in `data.sha256`. Nine out-of-sample controls (naive, filters off, 1M/5M size). 25 tests including end-to-end through `BacktestEngine`. Found and fixed an engine-timing pitfall. |
| #3385 (not yet labelled) | duongnq2798 | Volatility-managed 12-coin basket, C# | Development 2020-2023, holdout 2024-2026 run once, frozen by SHA-256 with four pass criteria. A six-step ablation ladder (each rule must show what it adds), double-cost and market-order variants, one-at-a-time sensitivity, `verify` tool that rebuilds the equity curve from fills, tests. Honest: did not beat BTC in the holdout. Admits the freeze is not provable from git history. |
| #2701 (shortlisted) | cipoklean | Funding-spread reversal, BTC/ETH perpetuals, JSON | Binance Vision 2024-01 to 2026-11, every zip checked against Binance's checksum. Independent Python verifier replays entries, exits and stops and reconciles P&L and funding exactly. 60-run and 21-run parameter studies. States t-statistics (1.27, 0.52) and calls it "not demonstrated alpha". |
| #3765 (not yet labelled) | kangmochi | Path-guarded compression bracket, C# | 177 data zips SHA-256 verified, 207-scenario path-fragility "certificate", 22 tests, replay verifier with tamper tests, determinism hashes, two engine edge cases documented with tests. |
| #3320 (not on page 1 of the title search) | Square-4 | Evening dip retest, JSON | A published time-of-day effect tested after its research sample, placebo run at all 24 hours, pass mark set beforehand and reported as failed, cost decomposition in basis points, `check.py` replays all fills. |

Next tier (read, not ranked): #2549 value averaging with a DCA benchmark and pre-registration; #461 pullback by
distance on real 1h data with three windows, a double-fee run and a benchmark; #2813 daily trend with a benchmark;
#615 red-streak fade with controls; #3379 inventory-skew market maker on the sample catalog.

## Judging criteria as published

From `examples/community/README.md` and `.github/hackathon/README.md`:

- An original strategy; "changing only the numbers in an example does not qualify".
- README: the trading idea, market, candle timeframe or tick input, entry and exit conditions, position sizing and
  risk rules, the exact commands to run it and reproduce the figures.
- `strategy.json` (version 2 document) or C# source with project and build/load instructions.
- `backtest.json`: market data and window, starting balances, fee and fill assumptions, parameter overrides, seed.
- `result.json` from that configuration; the README points to figures a reviewer can check (fills, final account
  value, maximum drawdown) with currency and units.
- Reproducibility: Engine commit or release, the exact dataset (generator command, seed and parameters, or source,
  period, acquisition command and checksum).
- The team builds, validates and backtests every strategy itself; judges compare accepted submissions by quality and
  pay the strongest.

## Rubric (100 points), derived from those criteria

| # | Criterion | Points | What earns full marks |
| --- | --- | ---: | --- |
| 1 | Originality | 15 | An idea no other entry has, not an indicator recombination |
| 2 | Edge with a reason | 10 | A stated mechanism, literature, and what it costs |
| 3 | Risk rules and sizing | 10 | Explicit, enforced at the venue, tested |
| 4 | Reproducibility | 15 | Exact commands, engine commit, data provenance with checksums or a fingerprint, determinism shown |
| 5 | Robustness evidence | 20 | Many independent datasets incl. adverse regimes, parameter sweep, holdout or pre-registration, controls |
| 6 | Honest figures, fee awareness | 10 | Controls at matched exposure, fees separated, limitations stated, nothing oversold |
| 7 | Independent verification | 10 | A replay that does not use the strategy's code, plus tests through the engine |
| 8 | Real-data evidence | 10 | Run on real exchange data with checksums |

## Scores

| Entry | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | Total |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| #3342 Babyhex7 | 13 | 8 | 10 | 15 | 18 | 10 | 10 | 10 | **94** |
| #3385 duongnq2798 | 11 | 9 | 10 | 14 | 18 | 10 | 10 | 10 | **92** |
| #2701 cipoklean | 13 | 8 | 7 | 15 | 15 | 10 | 10 | 10 | **88** |
| #3765 kangmochi | 11 | 6 | 9 | 14 | 17 | 8 | 10 | 10 | **85** |
| #3320 Square-4 | 11 | 9 | 8 | 13 | 15 | 10 | 8 | 10 | **84** |
| Sireadell #387 round-number bid, before | 8 | 7 | 6 | 11 | 3 | 5 | 2 | 0 | **42** |
| Sireadell #388 quiet-market grid, before | 7 | 5 | 7 | 11 | 3 | 5 | 2 | 0 | **40** |
| #387 after this update | 8 | 7 | 6 | 13 | 9 | 9 | 3 | 0 | **55** |
| #388 after this update | 7 | 5 | 7 | 13 | 9 | 9 | 3 | 0 | **53** |
| **New: sireadell-drawdown-floor, now** | 14 | 9 | 10 | 15 | 18 | 10 | 10 | 3 | **89** |
| **New, after the PC real-data run** | 14 | 9 | 10 | 15 | 20 | 10 | 10 | 10 | **98** |

The scores are my judgement against the rubric, not the judges'. #387 and #388 before the update lost points for two
factual errors: #387 stated a 0.02 %/0.05 % fee where the instrument charges 0.1 %, and both claimed to be the only
entry using `level.round` / `act.grid`, which is no longer true. Both are corrected.

#387 and #388 cannot reach the top tier on documentation alone: on the sample catalog their gross is the generator's
upward drift (shown in the updated READMEs) and they lose after fees in all ten stretches. Their honest ceiling
without real data is mid-field. The new entry is the one built to place.

## The bar

To beat #3342 the new entry must have all of these; status after this work:

| Requirement | Status |
| --- | --- |
| An idea absent from all ~500 community PRs, with a mechanism and literature | Done: TIPP with a rolling 30-day peak (Black and Jones 1987, Perold and Sharpe 1988, Estep and Kritzman 1988); no PR mentions it |
| A claim that is checkable on every run, not a backtest return | Done: "never closes more than 10 % below its best equity of the last 30 days"; checked by an independent replay on every run |
| Many independent datasets including adverse regimes, never tuned to one seed | Done: 30 markets (10 seeds x up/flat/down) built from the Engine's own generator, candle fingerprint published |
| Controls at matched exposure | Done: constant 40 %, buy 40 % and hold, buy 95 % and hold, same code |
| A parameter sweep large enough to show the claim is structural | Done: 600 runs (5 multipliers x 4 floors x 30 markets); worst excess over the promised floor 0.0017 points |
| A cost of the design shown, not hidden | Done: the rolling-window table (1-day window loses 22.5 % in falling markets); upside given up vs holding |
| Determinism shown | Done: two complete runs of all 780 robustness runs gave byte-identical tables; core result replays to 0 USDT |
| Independent verification and engine-level tests | Done: `check` replays cash and coin from fills against catalog closes; 27 tests incl. a 40 % crash inside one candle |
| Exact commands, engine commit, no network for the core | Done |
| Real exchange data with checksums, criteria fixed before the data is read, provable from history | Ready, not run: Binance 1h 2018-01 to 2026-11 via `tool binance` (checks Binance's published SHA-256), configs and pass criteria committed and frozen by SHA-256 before any real candle was read; must run on Sireadell's PC (exchange hosts are blocked here) |
| Results reported whether they pass or fail | Committed to in the README; the PC steps say how |

Until the real-data run is done the entry scores 89 by this rubric, between #2701 and #3385. With it, it is the only
entry whose pre-registration is provable from git history (rules and configs pushed before the results), which is
the one thing #3385 admits it cannot show.
