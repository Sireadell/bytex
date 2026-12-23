# Run report track: benchmark (23 Dec 2026, upstream main 0cc833d)

## The field

| | Count | How counted |
|---|---:|---|
| Issues titled "run report" | 356 | `search/issues` with `is:issue "run report" in:title` |
| Run-report issues, title or `run-report` label | 359 | union of the title search and `label:run-report` (196 carry the label) |
| Shortlisted (`shortlisted` label) | 241 | 134 of them also carry `run-report`; the rest have only the title |
| `bounty-accepted` | 0 | applied only after the 6 Jan 2027 deadline |
| Paid places | 40 × $5 | one report per person, updates reviewed together |

So about 1 in 6 shortlisted reports gets paid. Shortlisting only means the technical check passed, so the 40 places are decided on quality alone.

Rough shape of the shortlisted 241, from a script over the bodies (heuristics, so ±a few): 167 name a commit, 27 have a per-venue Markdown table, 116 do a determinism or identical-output check, 74 run the `documents validate` path, 44 are Windows, 15 macOS, and only 8 say anything substantial about Studio. Median body is 3,880 characters. Sireadell's #389 is 2,271 characters, 197th of 241 by length.

## Published criteria

Nothing beyond the run-report form and one paragraph of the hackathon README:

- The form (`.github/ISSUE_TEMPLATE/run-report.yml`), required: OS and version; `dotnet --version`; quick start from a clean checkout and `backtest-ema-cross`, whether build and backtest passed, with the result or first error; live venue check (`BYTEX_LIVE_VENUE_TESTS=1 dotnet test tests/Bytex.Adapters.Tests --filter "FullyQualifiedName~Live"`, PowerShell variant given); live venue results: "the exchanges that passed, failed, or could not be tested. For a failure, include the exchange and the error"; the test log; what worked, broke, was unclear; AI use (Yes/No). Optional: first ten minutes in Studio.
- `.github/hackathon/README.md`: "We count one report per person and review updates together. A well-documented failure can qualify just as a successful run can." Judges "compare accepted submissions by quality under the published criteria".

## Rubric derived from those criteria (100 points)

| | Criterion | Points | What full marks looks like |
|---|---|---:|---|
| A | Every form field answered, optional Studio addressed | 10 | Nothing left as "_No response_"; Studio tried or a reason given |
| B | Environment and reproducibility | 10 | OS build, SDK and runtime, full commit SHA, hardware, network location, clean-checkout method |
| C | Quick start and EMA backtest | 15 | Exact commands, pass/fail, timings, verbatim result block, a determinism check that others can compare (fill hash) |
| D | Live venue results | 20 | Per-family table (17 families, 45 checks), the exchange and the error for each failure, the 45-versus-filter-total distinction, timings |
| E | Live venue log | 10 | Real console log, verbatim, readable (collapsed), within the issue size limit |
| F | Findings that help maintainers | 20 | New, reproduced on current main, with file and line, checked against existing issues and PRs, separated from known items |
| G | Clarity and organisation | 5 | Scannable, tables, no padding |
| H | Honesty | 10 | Environment failures never presented as engine bugs; what was and was not re-run is stated; AI use described |

## The strongest rivals (10 read in full, top 5 ranked)

Read in full: #16, #1429, #3338, #2527, #3239, #1010, #2610, #1243, #2601, #473, plus #3392 and #1178 (#3392 is not shortlisted yet but is the strongest Windows report and is likely to be).

| Rank | Report | A | B | C | D | E | F | G | H | Total |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| (not yet shortlisted) | #3392 duongnq2798, Windows 10 22H2 | 8 | 9 | 15 | 18 | 8 | 19 | 5 | 10 | **92** |
| 1 | #3338 abcliu110, Debian 13 | 8 | 10 | 14 | 19 | 9 | 15 | 5 | 10 | **90** |
| 2 | #3239 Square-4, Windows 11 | 10 | 9 | 12 | 18 | 8 | 18 | 5 | 9 | **89** |
| 3 | #1010 therealXiaomanChu, macOS arm64 | 8 | 9 | 15 | 18 | 8 | 12 | 5 | 9 | **84** |
| 4 | #1429 OTCMGrove, Debian 13 | 7 | 9 | 12 | 18 | 9 | 12 | 5 | 10 | **82** |
| 5 | #1243 newgame812007-bit, Windows 10 | 7 | 9 | 11 | 16 | 8 | 15 | 5 | 10 | **81** |
| – | #16 driftwork-dev, NixOS (longest, 47 KB) | 8 | 9 | 12 | 17 | 9 | 12 | 4 | 9 | 80 |
| – | **#389 Sireadell (current)** | 6 | 5 | 8 | 5 | 4 | 9 | 4 | 8 | **49** |

What each does well:

- **#3392**: 45/45 per-family table with slowest test; fill-line SHA-256 (`59881395…`) on two runs; NuGet 1.0.1 package build gives the same figures as source; Docker build failure reproduced on a hosted runner with a fix PR (#3387); offline suite per-project counts; a three-hour paper node; separates known items (#946, #3239, #345) from new ones.
- **#3338**: full SHA and egress location; determinism by byte comparison; `--list-tests` proving 72 = 45 live + 27 offline and a scoped re-run giving 33/45; every failing case listed with the venue's verbatim refusal; offline suite per project with wall time; points to open PRs (#2060, #2736) instead of claiming novelty.
- **#3239**: root-caused the slow live check to `LiveHistoryShapeTests.FetchAsync` re-listing whole derivative families (per-test durations table); the 27-offline-tests filter issue with examples; the only detailed Windows Studio 1.2.2 walkthrough (`lease_required`); Windows PATH-after-winget note; ran twice.
- **#1010**: SHA-256 of the 257 `OrderFilled` lines across two runs (`136e6001…`); per-venue table with an initial-run vs isolated-retry vs full-rerun comparison for two Binance timeouts; README snippet (10/20, size 1) vs runnable example (10/30, 0.5) mismatch with links.
- **#1429**: clean per-family failure table with error text; explains 65 = 45 + 20; repeats the run on two dates with the same result.
- **#1243**: a real Windows-only blocker (Roslyn CET error on unpatched Windows 10 until KB5066791) with the fix; per-venue timings.

Common to all of them: verbatim result block, the 45-versus-total point, per-venue results with errors, and at least one finding with a cause.

## Where #389 loses points today

- Studio field blank; OS is "Linux x64 (cloud container, kernel 6.18)" with no distro, hardware or network.
- No verbatim result block, no determinism check.
- Live results: all 45 failed at a sandbox proxy, so the live section has no venue data at all. This is the biggest gap (D and E).
- Findings are from a0e400c; two of them are already fixed on 0cc833d (validate now blocks a below-min parameter; `ShippedExampleTests` now skips `result.json`), and the report does not say so.
- No file or line references, no links to the issues behind the findings.

## The bar

To beat #3392 and #3338 (90-92), the updated #389 must have all of the following:

1. **A real live check from Sireadell's Windows PC on 0cc833d**: per-family table for all 17 families (45 checks) with pass/fail, slowest test and the exact error for each failure; a per-venue rollup; both counts (template filter total and the 45 in `Bytex.Adapters.Tests.Live`); wall time; TRX-derived, not hand-typed.
2. **Two operating systems, one commit**: the Linux container run done here and the Windows run, with build and EMA timings side by side.
3. **A fill-level determinism check that links to other reports**: SHA-256 of the 257 `OrderFilled` lines on both machines, two runs each. Here on Linux it is `59881395dab529e5292e03ed9d99919bbb61d2d42a107d35f2943cdde8b5ba1a`, the same as #3392 on Windows 10; the a0e400c build here gives `136e6001…`, the same as #1010 on macOS arm64.
4. **A verified explanation of why the EMA figures changed between a0e400c and 1.0.1**: a fill-by-fill diff of both builds (same 257 fills, same order ids and quantities; 172 prices moved, all 86 changed buys up and all 86 changed sells down), traced to `OrderMatchingEngine.cs:1305-1310`, and the wording conflict between `CHANGELOG.md`/`docs/migration-v2.md:11` ("when slippage applies") and `docs/concepts/backtesting.md:279` plus the code (every plain market order filled at a candle close, with `FillModel` slippage at its default 0). #3748 guessed the cause; this proves it.
5. **The documents flow run end to end** (examples, validate without and with a catalog, sample catalog, document backtest) with exact outputs, and one new, precise finding from it: the `[BTC]` line of the document backtest says `pnl 0.00 (5.00%)` because `Results.cs:293-297` takes a non-settlement currency's return from its balance change while its P&L stays 0.
6. **Every finding checked against existing issues and PRs**, known ones cited by number (cli.md `--columns`: #8, #1230, #2824; filter: #2060; CLI stack traces: #1421, #1637), new ones marked as new, items from the first run marked fixed or still present on 0cc833d.
7. **Windows specifics** no rival covers: the template's PowerShell variable stays set for the rest of the session (a later full `dotnet test` then runs the 45 network checks), and there is no `cmd.exe` form; README CLI commands leave `catalog/`, `documents/` and `reports/` untracked at the repository root.
8. **Offline suite on Windows** with per-project counts (optional but cheap: one command, ~15 min).
9. Within GitHub's 65,536-character body limit, logs collapsed in `<details>`, AI use described in a sentence.

Target score: 96-98 (A 9-10, B 10, C 15, D 19-20, E 9, F 19-20, G 5, H 10).

## Appendix: systematic sample of 41 shortlisted reports

Every 6th shortlisted report in descending body length. Columns are script heuristics over the body: names a commit, has a Markdown table, mentions the 45 live checks, determinism check, Studio text, documents path.

| Report | Chars | Commit | Table | 45 live | Determinism | Studio | Documents | OS |
|---|---:|:-:|:-:|:-:|:-:|:-:|:-:|---|
| #16 | 47385 | y | - | y | y | - | - | Linux/other |
| #1010 | 17838 | y | y | y | y | - | - | macOS |
| #519 | 15213 | - | - | - | - | - | - | Linux/other |
| #372 | 14271 | y | - | y | y | - | - | Windows |
| #2700 | 12827 | - | - | - | y | - | - | Linux/other |
| #1249 | 11301 | y | - | y | y | - | - | Linux/other |
| #2658 | 10587 | y | - | y | - | - | - | Linux/other |
| #693 | 9345 | y | - | y | - | - | - | Linux/other |
| #2554 | 8483 | y | - | y | y | - | y | Linux/other |
| #2553 | 7204 | - | - | y | - | - | - | Linux/other |
| #3332 | 6472 | y | - | y | y | - | y | Linux/other |
| #2405 | 5960 | - | y | - | y | - | - | Linux/other |
| #143 | 5648 | y | y | y | - | - | - | Windows |
| #2307 | 5496 | y | - | y | - | - | - | Linux/other |
| #2293 | 4997 | y | - | - | y | - | - | Linux/other |
| #2393 | 4729 | y | - | y | y | - | y | Linux/other |
| #2062 | 4379 | y | - | - | - | - | - | Linux/other |
| #3269 | 4238 | y | - | - | y | - | y | Linux/other |
| #2406 | 4088 | y | - | - | y | - | y | Linux/other |
| #2611 | 3969 | y | - | - | - | - | y | Linux/other |
| #2229 | 3886 | y | - | - | - | - | y | Linux/other |
| #3348 | 3784 | y | - | y | y | - | y | Linux/other |
| #429 | 3539 | y | - | y | - | - | y | Linux/other |
| #2396 | 3391 | y | - | - | y | - | - | Linux/other |
| #1346 | 3311 | - | - | y | - | - | - | Linux/other |
| #2433 | 3207 | - | - | - | - | - | - | Windows |
| #45 | 3032 | - | - | - | y | - | - | Windows |
| #1643 | 2869 | - | - | - | - | - | - | macOS |
| #2481 | 2737 | - | - | - | - | - | - | macOS |
| #3307 | 2674 | - | - | - | y | - | - | Linux/other |
| #2916 | 2599 | y | - | - | y | - | y | Linux/other |
| #2976 | 2531 | - | - | - | - | - | - | Linux/other |
| #2923 | 2342 | - | - | - | - | - | y | Linux/other |
| #2695 | 2205 | - | - | - | y | - | - | Linux/other |
| #681 | 2062 | y | - | - | y | - | - | Linux/other |
| #3328 | 1987 | y | - | - | y | - | - | Linux/other |
| #2662 | 1765 | - | - | - | - | - | - | Linux/other |
| #2320 | 1639 | - | - | - | y | - | - | Linux/other |
| #2076 | 1527 | - | - | - | - | - | - | Linux/other |
| #2551 | 1433 | - | - | - | y | - | y | Linux/other |
| #2414 | 1179 | y | - | - | - | - | - | Linux/other |

## Sireadell's updated entry (ENTRY.md) against the bar

| | A | B | C | D | E | F | G | H | Total |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| #389 now | 6 | 5 | 8 | 5 | 4 | 9 | 4 | 8 | 49 |
| ENTRY.md, Linux parts only (done here) | 8 | 9 | 15 | 6 | 5 | 19 | 5 | 10 | 77 |
| ENTRY.md with the PC run filled in (projected) | 9 | 10 | 15 | 20 | 9 | 19 | 5 | 10 | **97** |

Bar items 2-7 and 9 are done in ENTRY.md from runs on this machine. Items 1 and 8 (live check with real network, Windows offline suite) and the Windows half of items 2 and 3 need PC-STEPS.md. Without the PC run the entry stays well short of the top rivals on D and E, so the PC run is not optional.
