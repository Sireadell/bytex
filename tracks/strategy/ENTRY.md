# Community strategy track: what to post

Three pull requests. Nothing here has been pushed or posted. Branches are in the shared clone
(`/home/claude/bytex-trade`, worktree `t-strat`); patch files of the same commits are in `patches/` beside this file.

| PR | Local branch | Commits on top of what is on the fork | Push (fast-forward) |
| --- | --- | --- | --- |
| **New**: drawdown floor | `sireadell-drawdown-floor` (from `origin/main` 0cc833d) | `bb1dda6` | `git push fork sireadell-drawdown-floor`, then open a PR to `BYTEX-TRADE/bytex:main` |
| #387 round-number bid | `sireadell-round-number-bid` | `d5b2379` (the existing 1.0.1 rerun) + `3cac873` | `git push fork sireadell-round-number-bid` |
| #388 quiet-market grid | `sireadell-quiet-market-grid-docs` (the branch `sireadell-quiet-market-grid` is checked out in another worktree, so it was not moved) | `3ee07b8` (the existing 1.0.1 rerun) + `ca458a4` | `git push fork sireadell-quiet-market-grid-docs:sireadell-quiet-market-grid` |

Order matters for the new entry: **push it and open the PR before the real-data run in PC-STEPS.md.** The README
says the real-data configuration and pass criteria were frozen before any real candle was read; a public push before
the results is what lets anyone check that from the PR's history.

---

## 1. New PR

**Title**

```
feat(community): add sireadell-drawdown-floor, a C# drawdown-floor (TIPP) strategy with 780 robustness runs and a pre-registered real-data check
```

**Body**

````markdown
## What and why

Adds `examples/community/sireadell-drawdown-floor/`: a compiled C# strategy for BTC/USDT spot, long only, cash account.

**The idea.** It makes no forecast. It decides how much BTC to hold so that the account never closes more than 10 % below its best equity of the last 30 days, while still taking part when the price rises: it holds 4 x (equity - floor), with the floor at 90 % of the best equity of a rolling 30-day window, and keeps a resting stop at the price where equity would meet the floor. This is constant proportion portfolio insurance (Black and Jones 1987; Perold and Sharpe 1988) with the TIPP ratchet (Estep and Kritzman 1988); the rolling window is the one change, so one bad month does not leave the account in cash for good. No other community PR uses portfolio insurance.

**The claim is checkable on every run, and it held on every run.** In 600 parameter runs (multipliers 2 to 8, floors 80 to 95 %) over 30 markets, the worst drawdown exceeded the floor the run was set to by at most 0.0017 percentage points.

| 30 markets, 10 seeds each, 20,000 one-minute candles | UP: mean return | FLAT | DOWN | Worst drawdown, DOWN |
| --- | ---: | ---: | ---: | ---: |
| **Floor rule (submitted)** | **+36.4 %** | **-0.3 %** | **-9.6 %** | **10.00 %** |
| Constant 40 % (same code, same band) | +37.7 % | -0.7 % | -26.1 % | 32.08 % |
| Buy 40 % and hold | +47.7 % | -0.6 % | -21.5 % | 25.27 % |
| Buy 95 % and hold | +113.1 % | -1.4 % | -51.0 % | 59.77 % |

The markets are the Engine's own generator (`TestData.RandomWalkBars`, the function behind `write-sample-catalog`) with seeds 1 to 10, as generated (UP), with its drift divided out (FLAT) and played backwards (DOWN). Seed 7's first 5,000 UP candles are exactly the standard sample catalog; a test checks it. The UP column is mostly the generator's drift; the difference between rows is the point.

**Submitted run** (standard sample catalog, seed 7, 5,000 candles, 100,000 USDT, 0.1 % per fill), figures in `result.json`: 6 orders, 3 fills, `totalPnl` +5,644.93 USDT (+5.64 %), `totalCommissions` 44.18, `maxDrawdown` 991.44 (0.99 %), ending 64,134.44 USDT and 0.721619 BTC. On this rising catalog the rule earns 0.35 points less than buying 40 % and holding, which is the cost of the insurance when it is not needed; the README says so.

**Real data, pre-registered.** `evidence/real/` holds the configurations for Binance spot BTCUSDT 1h, January 2018 to November 2026 (about 78,000 candles from `data.binance.vision`, each monthly file checked against Binance's published SHA-256 by `tool binance`), and the README states the pass criteria. They are frozen by SHA-256 in `evidence/real/FROZEN.sha256` and pushed in this PR before any real candle was read. Results will follow in a later commit of this PR, whether they pass or not.

### What is in the folder

| Path | Contents |
| --- | --- |
| `strategy/` | the strategy, settings, the rule's arithmetic (`FloorRule.cs`) and the plugin class |
| `backtest.json`, `result.json` | the submitted run |
| `tool/` | `catalog` (the 30 markets, prints a candle fingerprint), `check` (independent replay), `summary`, `binance` (real-data importer) |
| `tests/` | 27 tests |
| `evidence/` | controls, regimes (120 runs), sweep (600 runs), window (60 runs): each a batch configuration plus the table the Engine wrote |

### Reproduce

From the repository root, Engine 1.0.1 (`0cc833d`), .NET 10 SDK:

```sh
dotnet build examples/community/sireadell-drawdown-floor/strategy -c Release -o ./data/drawdown-floor/plugins/drawdown-floor
dotnet run --project examples/Bytex.Examples -c Release -- write-sample-catalog ./catalog 5000
dotnet run --project src/Bytex.Cli -c Release -- --plugins ./data/drawdown-floor/plugins backtest --config examples/community/sireadell-drawdown-floor/backtest.json --output ./reports
dotnet run --project examples/community/sireadell-drawdown-floor/tool -c Release -- check --result reports/sireadell-drawdown-floor/result.json --catalog ./catalog --candle-series bx-candle:v2/SIM/BTCUSDT/minute/1/last/provider
```

`check` rebuilds cash and coin from the fills alone and values them at each close from the catalog; it reports `PASS equity curve: 5000 points compared, largest gap 0 USDT`, every fill inside its candle, and the floor. The robustness batches (about three minutes on four cores) and the exact output to expect are in the README; two complete runs gave byte-identical tables.

## Tests

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

`dotnet test examples/community/sireadell-drawdown-floor/tests -c Release`: 27 of 27 pass. They cover the rule's arithmetic against hand-worked values and a brute-force window maximum; end-to-end runs through `BacktestEngine` on written candles (the first buy, a 600-minute fall where the floor holds and the 40 % mix loses far more, a 40 % crash inside one candle met by the floor stop and the same crash without it, no trading inside the band, determinism); the regime markets against the Engine's generator; and the Binance kline parser (milliseconds, microseconds, header). The strategy, tool and test projects build with 0 warnings. `tests/Bytex.Cli.Tests` with this folder in place: 358 of 358 pass (Linux, SDK 10.0.116). The rest of the suite was not run, because this PR changes nothing outside the folder.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

The last two do not apply: no engine code and no dependencies change. All money is `decimal`; numbers are written with `InvariantCulture`.

AI use: built with Claude Code. Every run and test above was executed; every figure comes from the Engine's own output files.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
````

---

## 2. Updated body for #387 (paste over the old one)

````markdown
## What and why

Adds `examples/community/sireadell-round-number-bid/`: a limit buy resting a few dollars above the round number under the price (`level.round`, step 250 USDT), cancelled if unfilled after 15 bars, with a fixed 0.25 % stop and 0.45 % target. It joins the queue of bids that gather just above round prices (Osler 2003) before the price gets there; the other round-number entries (#2198, #2535) enter with a market order after a reclaim or a second touch.

**Submitted run** (sample catalog, seed 7, 5,000 one-minute candles, 1,000,000 USDT and 10 BTC, 0.1 % per fill), figures in `result.json`: 377 orders, 245 fills, 123 positions (122 closed), `totalPnl` -254.34 USDT after `totalCommissions` 612.76, `maxDrawdown` 266.21.

**New in this update: robustness.** `stretches.json` runs the unchanged configuration over ten non-overlapping 5,000-candle stretches of the 50,000-candle sample series (the Engine's batch `periods`; its table is committed as `stretches_USDT.csv`). Stretch 1 reproduces the submitted run exactly.

| | Positions closed | Before fees | Fees | Net |
| --- | ---: | ---: | ---: | ---: |
| 10 stretches | 1,512 | +4,092.44 | 7,582.54 | -3,490.10 |
| Range per stretch | 122 to 161 | +238 to +559 | 613 to 808 | -227 to -504 |

Positive before fees and negative after fees in all ten. The README shows that the gross is about what the generator's upward drift pays a 2,500 USDT long held 26.6 minutes, not a round-number effect (the generator has no order book), and that the strategy would break even at about 0.054 % per fill.

**Corrections in this update:** the fee is 0.1 % per fill (the README had said 0.02 % maker / 0.05 % taker), and the claim that no other entry uses `level.round` is removed. The committed `result.json` reproduces on `main` at `0cc833d` apart from run times. The strategy is unchanged.

```sh
dotnet run --project src/Bytex.Cli -- documents validate --document examples/community/sireadell-round-number-bid/strategy.json
dotnet run --project examples/Bytex.Examples -- write-sample-catalog ./catalog 5000
dotnet run --project src/Bytex.Cli -- backtest --config examples/community/sireadell-round-number-bid/backtest.json --output ./reports
dotnet run --project examples/Bytex.Examples -- write-sample-catalog ./catalog-50k 50000
dotnet run --project src/Bytex.Cli -- --log-level Warning backtest --config examples/community/sireadell-round-number-bid/stretches.json
```

## Tests

- [ ] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally
- [x] Not applicable (documentation, comments, build scripts only), because: this adds a strategy document, its backtest and batch configurations and their results only. `documents validate` reports valid with 0 warnings, with and without `--catalog`, and both runs reproduce their figures. On `main` at `0cc833d` with this folder in place, `ShippedExampleTests`, `ShippedArtifactsTests` and `ExampleStrategyTests` pass (52 of 52), `result.json` and `stretches.json` included.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)
````

---

## 3. Updated body for #388 (paste over the old one)

````markdown
## What and why

Adds `examples/community/sireadell-quiet-market-grid/`: an `act.grid` buy grid that only runs while ADX stays under 20 for 10 bars, lays 5 post-only levels from 0.5 to 3 ATR under the price, stands down when ADX goes over 25 or the daily loss limit is hit, and sells what it holds at market when it stands down. #2739 also gates a grid on the regime, with a fixed range; this one measures its range in ATR when it arms and is flat after every stand-down.

**Submitted run** (sample catalog, seed 7, 5,000 one-minute candles, 1,000,000 USDT and 10 BTC, 0.1 % per fill), figures in `result.json`: 741 orders (490 grid limits filled, 162 cancelled, 61 post-only refusals, 28 market closes), 518 fills, 95 positions all closed, `totalPnl` -186.22 USDT after `totalCommissions` 293.97, `maxDrawdown` 187.79.

**New in this update: robustness.** `stretches.json` runs the unchanged configuration over ten non-overlapping 5,000-candle stretches of the 50,000-candle sample series (the Engine's batch `periods`; its table is committed as `stretches_USDT.csv`). Stretch 1 reproduces the submitted run exactly.

| | Positions closed | Before fees | Fees | Net |
| --- | ---: | ---: | ---: | ---: |
| 10 stretches | 746 | +2,091.11 | 4,865.41 | -2,774.30 |
| Range per stretch | 51 to 95 | +108 to +320 | 275 to 688 | -135 to -425 |

Positive before fees and negative after fees in all ten; no stretch's drawdown reached 430 USDT. The README works through one grid level's fees (a 0.1 % take-profit against a 0.2 % round trip), gives the break-even fee (about 0.043 % per fill), explains the 61 refusals ("post-only order would have crossed the book"), and says why the gross on this generator is not evidence of a range edge.

**Correction in this update:** the claim that no other entry uses `act.grid` is removed. The figures in the old PR description (742 orders, -172.21 USDT) were from before the 1.0.1 rerun; the ones above are from the committed `result.json`, which reproduces on `main` at `0cc833d` apart from run times. The strategy is unchanged.

```sh
dotnet run --project src/Bytex.Cli -- documents validate --document examples/community/sireadell-quiet-market-grid/strategy.json
dotnet run --project examples/Bytex.Examples -- write-sample-catalog ./catalog 5000
dotnet run --project src/Bytex.Cli -- backtest --config examples/community/sireadell-quiet-market-grid/backtest.json --output ./reports
dotnet run --project examples/Bytex.Examples -- write-sample-catalog ./catalog-50k 50000
dotnet run --project src/Bytex.Cli -- --log-level Warning backtest --config examples/community/sireadell-quiet-market-grid/stretches.json
```

## Tests

- [ ] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally
- [x] Not applicable (documentation, comments, build scripts only), because: this adds a strategy document, its backtest and batch configurations and their results only. `documents validate` reports valid with 0 warnings, with and without `--catalog`, and both runs reproduce their figures. On `main` at `0cc833d` with this folder in place, `ShippedExampleTests`, `ShippedArtifactsTests` and `ExampleStrategyTests` pass (52 of 52), `result.json` and `stretches.json` included.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)
````
