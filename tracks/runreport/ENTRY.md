# ENTRY: updated body for issue #389 (edit, not a new issue)

Fill every `{{...}}` from PC-STEPS.md, then post with `gh issue edit 389 --repo BYTEX-TRADE/bytex --title "..." --body-file ...` only after Sireadell says yes. Everything outside the `{{...}}` placeholders was run on 23 Dec 2026 in a Linux x64 container on commit 0cc833d; the logs are in `logs/` next to this file. If a PC result contradicts a sentence, change the sentence.

## Title

```
Run report: Sireadell — Windows {{PC_OS_SHORT}} + Ubuntu 24.04, .NET {{PC_SDK}} / 10.0.116, Engine 1.0.1 (0cc833d): build and EMA pass on both with identical fills, live {{PC_LIVE_45_PASS}}/45{{PC_TITLE_PLACE}}
```

## Body

===== BODY START =====
### Operating system and version

Two machines, same commit (`0cc833dadc17d5e616a2109f1c7f184541184ab8`, main on 22 Dec 2026, Engine 1.0.1):

| | Windows PC (live check) | Linux container (no exchange egress) |
|---|---|---|
| OS | {{PC_OS}} | Ubuntu 24.04.5 LTS, x86_64, kernel 6.18.44 |
| CPU / RAM | {{PC_CPU}}, {{PC_RAM}} | Intel Xeon @ 2.80 GHz, 4 vCPU, 15 GiB |
| Shell | {{PC_PS}} | bash |
| Network | {{PC_NETWORK}} | sandboxed; outbound HTTPS only through a proxy that refuses exchange hosts |
| Checkout | fresh `git clone`, `git checkout --detach 0cc833d` | clean worktree at 0cc833d, no `bin/` or `obj/` |

This replaces my first report (14 Dec, a0e400c, Linux only, no venue reachable). Items from that run are re-checked at the end of the feedback section.

### .NET SDK version

Windows: `{{PC_SDK}}` (host {{PC_RUNTIME}}). Linux: `10.0.116` (host 10.0.16). `global.json` asks for 10.0.100 with `latestFeature`, so both resolve to the installed SDK.

### Quick start and EMA backtest

README quick start, commands exactly as written, then the EMA example twice:

```text
dotnet build
dotnet run --project examples/Bytex.Examples -- backtest-ema-cross
```

| Step | Windows | Linux |
|---|---|---|
| `dotnet build` | passed, 0 warnings, 0 errors, {{PC_BUILD_ELAPSED}} ({{PC_BUILD_WALL}} wall) | passed, 0 warnings, 0 errors, `Time Elapsed 00:01:16.29` (77 s wall) |
| `backtest-ema-cross`, run 1 | passed, engine {{PC_EMA_ITER1}}, {{PC_EMA_WALL1}} wall | passed, engine 0.656 s, 7.0 s wall |
| `backtest-ema-cross`, run 2 | passed, engine {{PC_EMA_ITER2}}, {{PC_EMA_WALL2}} wall | passed, engine 0.725 s, 5.7 s wall |
| SHA-256 of the 257 `OrderFilled` lines | {{PC_HASH1}} / {{PC_HASH2}} | `59881395dab529e5292e03ed9d99919bbb61d2d42a107d35f2943cdde8b5ba1a` (both runs) |

Result block (Linux run 1; Windows {{PC_EMA_MATCH}}):

```text
Backtest 26b8fc80b52d4fd2a4ae315991a2f44b (TRADER-001)
  Period:      2025-01-01T00:01:00.0000000Z -> 2025-01-04T11:20:00.0000000Z
  Iterations:  5000 in 0.656s
  Orders:      178   Positions: 86 (closed 86, open 0)
  Win rate:    22.1 %   Winners: 19   Losers: 67   Avg duration: 00:35:41.8604651
  [USDT] start 1,000,000.00  end 997,033.61810062  pnl -2,966.38189938 (-0.30%)  realized -2,966.38189938  unrealized 0.00  fees 4,544.11309143
           max drawdown 3,103.47734354 (0.31%)  sharpe -12.98  sortino -11.02  profit factor 0.48  expectancy -34.49
  [BTC] start 10.00  end 10.00  pnl 0.00 (0.00%)  realized 0.00  unrealized 0.00  fees 0.00
           max drawdown 0.00 (0.00%)  sharpe 0.00  sortino 0.00  profit factor 0.00  expectancy 0.00
```

**Determinism across machines.** The hash is `grep -F 'OrderFilled(' run.log | sha256sum` (on Windows the same bytes from PowerShell: matching lines, LF-terminated, UTF-8). The Linux value equals the one #3392 got on Windows 10 at 9a6856b, so every fill price, quantity and fee matches across OS and across the 1.0.1 commits. I also built a0e400c here: its hash, `136e6001d53882ce320603cfc455f9bdb315bf0fe09d39f7a7ccd59d645ab0a2`, equals the one #1010 got on macOS arm64.

**Why the EMA figures changed after a0e400c (checked, not guessed).** Reports on a0e400c show `end 997,999.67`; 1.0.1 shows `997,033.61810062`. I ran the example on both commits here and compared the 257 fills line by line: the same order ids, sides and quantities in the same order, and 172 prices changed. All 86 changed buys fill higher and all 86 changed sells fill lower. That is the 1.0.1 candle-close rule in `src/Bytex.Backtest/OrderMatchingEngine.cs:1305-1310`: a plain market order priced from the candle close fills halfway from the close toward the high (buy) or low (sell). The example uses the default `FillModel` (`SimulatedExchange.cs:218`, `probSlippage = 0`), so the rule applies with slippage switched off. #3748 points at the same changelog line; the diff confirms it and shows the wording is the problem (see Unclear 1).

**Strategy documents path** (README "Command line" and `docs/getting-started/cli.md`), run from the repository root on Linux; Windows: {{PC_DOCS_MATCH}}.

| Command | Result | Wall |
|---|---|---:|
| `dotnet run --project src/Bytex.Cli -- documents examples --out ./documents` | `wrote` breakout-retest, ema-cross, support-bounce | 7.1 s |
| `... documents validate --document ./documents/ema-cross.json` | `INFO CONTEXT_SKIPPED: Instrument and data checks were skipped: no catalog or cache was supplied.` / `EMA cross: valid (0 warnings)` | 6.2 s |
| `dotnet run --project examples/Bytex.Examples -- write-sample-catalog ./catalog 5000` | `Wrote bx-market:v2/SIM/BTCUSDT and 5000 bars of bx-candle:v2/SIM/BTCUSDT/minute/1/last/provider` | 6.3 s |
| `... documents validate --document ./documents/ema-cross.json --catalog ./catalog` | `EMA cross: valid (0 warnings)` | 6.1 s |
| `... backtest --config examples/configs/backtest-document.json` | passed; report directory `reports/document-ema-cross/` with result.json, summary.txt, orders/fills/positions/accounts CSV, equity curves, tearsheet.html | 9.6 s |

```text
Backtest document-ema-cross (BACKTESTER-001)
  Period:      2025-01-01T00:01:00.0000000Z -> 2025-01-04T11:20:00.0000000Z
  Iterations:  5000 in 1.327s
  Orders:      173   Positions: 87 (closed 86, open 1)
  Win rate:    22.1 %   Winners: 19   Losers: 67   Avg duration: 00:35:20.2325581
  [USDT] start 1,000,000.00  end 968,236.56759607  pnl -3,001.37740393 (-0.30%)  realized -2,986.12240393  unrealized -15.255  fees 4,569.34301974
           max drawdown 3,261.06388256 (0.33%)  sharpe -12.43  sortino -10.77  profit factor 0.48  expectancy -34.39
  [BTC] start 10.00  end 10.50  pnl 0.00 (5.00%)  realized 0.00  unrealized 0.00  fees 0.00
```

**Offline suite** (`dotnet test`, live variable unset). Linux: 7,910 passed, 24 skipped, 0 failed, 820 s wall; per project Adapters 2,509 (5 skipped), Backtest 1,003, Cli 350 (11 min 18 s; the fixed 45 s node waits found in #345, fix PR #3389), Core 2,061, Data 413 (9 skipped), Documents 635, Indicators 511, Live 428 (10 skipped). Windows: {{PC_SUITE_LINES}}

### Live venue results

Windows PC, {{PC_NETWORK}}, no API keys, no orders. The template's PowerShell form, unchanged except for added loggers (`--logger "console;verbosity=normal" --logger "trx;..."`), which do not change the selection:

- Template filter `FullyQualifiedName~Live`: **{{PC_LIVE_TOTAL}} tests, {{PC_LIVE_TPASS}} passed, {{PC_LIVE_TFAIL}} failed**, `Total time` {{PC_LIVE_TTIME}} ({{PC_LIVE_TWALL}} wall).
- Of these, **45 are the live venue checks** in `Bytex.Adapters.Tests.Live`: **{{PC_LIVE_45_PASS}} passed, {{PC_LIVE_45_FAIL}} failed**. The other {{PC_LIVE_OTHER}} are offline tests whose names contain "live" or "delivery" (known: #3239, #3338; PR #2060).
- Second pass, `--filter "FullyQualifiedName~Bytex.Adapters.Tests.Live."` (45 tests): {{PC_SCOPED_PASS}} passed, {{PC_SCOPED_FAIL}} failed, {{PC_SCOPED_WALL}} wall.

Per family (17 families, from the TRX of the template run):

{{PC_FAMILY_TABLE}}

Per exchange:

{{PC_VENUE_TABLE}}

Failures: {{PC_FAILURE_NOTES}}

Slow families: {{PC_SLOW_NOTES}}

**Linux container (environment note only, not an engine result).** Same template command on the same commit: 72 tests, 27 passed, 45 failed, 71 s wall. All 45 failures are `HttpRequestException : The proxy tunnel request to proxy 'http://127.0.0.1:<port>/' failed with status code '403'`: the container's proxy refuses every exchange host before a request reaches the venue. All 27 offline tests the filter selects passed.

### Live venue test log

Windows, template run, trimmed to the 45 live-check result lines, their error messages and the summary (full console log and TRX kept locally; the full log is longer than an issue body allows):

<details><summary>BYTEX_LIVE_VENUE_TESTS=1 dotnet test tests/Bytex.Adapters.Tests --filter "FullyQualifiedName~Live" (Windows, trimmed)</summary>

```text
{{PC_LIVE_LOG}}
```

</details>

<details><summary>Linux container, same command (all 45 refused by the container's proxy)</summary>

```text
  Failed Bytex.Adapters.Tests.Live.LiveInstrumentShapeTests.What_a_venue_lists_still_has_the_fields_the_recordings_assert(family: "binance-spot", venue: "BINANCE") [1 s]
  Error Message:
   System.Net.Http.HttpRequestException : The proxy tunnel request to proxy 'http://127.0.0.1:<port>/' failed with status code '403'."
  Stack Trace:
     at System.Net.Http.HttpConnectionPool.EstablishProxyTunnelAsync(Boolean async, CancellationToken cancellationToken)
   ... (the same error for all 45 Live.* cases)
Failed!  - Failed:    45, Passed:    27, Skipped:     0, Total:    72, Duration: 1 m 1 s - Bytex.Adapters.Tests.dll (net10.0)
```

</details>

### What worked, what broke, and what was unclear?

**Worked**

- The quick start as written, on Windows and Linux: clean build with 0 warnings, the EMA example prints its summary, and the 257 fills are byte-identical across runs, across the two machines, and (by hash) with #3392 on Windows 10. The a0e400c build here matches #1010 on macOS arm64 the same way.
- The strategy documents path end to end: examples, validate without and with a catalog, the sample catalog, and the document backtest with a full report directory.
- `documents validate` now blocks a parameter below its minimum (`BLOCK PARAMETER_INVALID: Parameter 'fast' value 1 is below its minimum 2.`, exit 1). In my first report on a0e400c it passed validation and the backtest failed at start-up.
- `ShippedExampleTests` now skips a `result.json` (`tests/Bytex.Cli.Tests/ShippedExampleTests.cs:80`), so the community `result.json` no longer breaks the suite (my first report; issue #4 is still open).
- Live check: {{PC_LIVE_WORKED}}
- Offline suite: 0 failures on Linux{{PC_SUITE_WORKED}}.

**Broke**

- `docs/getting-started/cli.md` still shows `import-csv ... --columns timestamp,open,high,low,close,volume`. On 0cc833d the CLI refuses it: `'timestamp' is not a field=source pair. Write --columns close=4 or --columns close=last.` (exit 1); `--columns timestamp=0,open=1,high=2,low=3,close=4,volume=5` imports. Known, with three open PRs (#8, #1230, #2824); still unfixed on main.
- {{PC_BROKE}}

**Unclear**

1. **The 1.0.1 notes describe the candle-close fill rule as conditional; the code and the concepts page apply it to every candle-close market order.** `CHANGELOG.md:22` and `docs/migration-v2.md:10-12` say the halfway-to-the-extreme fill happens "when slippage applies". `docs/concepts/backtesting.md:279` and `OrderMatchingEngine.cs:1305-1310` apply it to any plain market order priced from the candle close, and the EMA example, with slippage at its default 0, has 172 of its 257 fills moved (diff above). Someone upgrading from an earlier build with slippage off would read the changelog as "no change for me" and then see their backtests move. Suggest: "A plain market order filled at a candle close now fills halfway toward the high (buy) or low (sell); the one-tick slippage setting is separate." An expected result line next to the quick-start command (#3748 asks for one too) would show at once that a run is right.
2. **The document backtest's `[BTC]` line reads `pnl 0.00 (5.00%)`.** The run ends holding 0.5 BTC, so the BTC balance goes from 10.00 to 10.50. `Results.cs:293-297` takes a currency's return from its balance change when no position settles in it (`basis = endBalance`), while its P&L is only that of positions settling in it (0). The same 0.5 BTC is already in the USDT line's marked equity (`unrealized -15.255`, return -0.30%). One row then shows a 5% return next to zero P&L, and a reader adding the two lines counts the position twice. Either derive the percentage from the P&L, or label the BTC line as a balance change. I found no existing issue on this.
3. **On Windows the template's PowerShell variable stays set.** `$env:BYTEX_LIVE_VENUE_TESTS = '1'` lasts for the rest of the PowerShell session ({{PC_ENV_CHECK}}), so a later plain `dotnet test`, which CONTRIBUTING describes as offline, runs the 45 network checks too. The form could add `Remove-Item Env:BYTEX_LIVE_VENUE_TESTS` after the command, and a `cmd.exe` line (`set BYTEX_LIVE_VENUE_TESTS=1`) for people not using PowerShell.
4. **The README's CLI commands leave three untracked folders at the repository root.** `documents examples --out ./documents`, `write-sample-catalog ./catalog` and `backtest --config examples/configs/backtest-document.json` write `documents/`, `catalog/` and `reports/`, and `.gitignore` covers none of them (`git status --short` shows `?? catalog/`, `?? documents/`, `?? reports/`; Linux and {{PC_GIT_STATUS}}). A contributor who runs the quick start and then `git add .` commits a Parquet catalog and a report tree. Adding `/catalog/`, `/documents/` and `/reports/` to `.gitignore` would be one line each.
5. The template filter counts {{PC_LIVE_TOTAL}} tests for 45 live checks (known, PR #2060), and every `dotnet test` prints `VSTEST_ARTIFACTS_DIRECTORY environment variable was not found ... outdated Microsoft.NET.Test.Sdk package reference` (Linux; Windows: {{PC_VSTEST_WARNING}}), which reads like a problem on a first run but changes nothing.
6. User errors in the CLI still end in `Unhandled exception:` with a stack trace, for example `catalog import-csv` before the instrument is in the catalog (`Instrument bx-market:v2/BINANCE/BTCUSDT is not in the catalog; add it first with 'catalog add-instrument'.`) and `backtest` with a parameter below its minimum. The messages are clear; the stack trace is noise. Same family as #1421 and #1637.

**Rechecked from my first report (a0e400c → 0cc833d)**

| First report | Now |
|---|---|
| `documents validate` accepted a value below its own min | Fixed: validate blocks it (above) |
| community `result.json` broke `ShippedExampleTests` | Fixed in the test (above); #4 still open |
| `risk.exit` stop filled only part of a large position | Not re-run; 1.0.1 lists "Corrected partial stop execution" (#189) |
| `risk.exit` trails to breakeven after 1R when `trail` is left out | Still the code path on 0cc833d: `src/Bytex.Documents/Catalog/Types/RiskNodes.cs:707-730` reads a missing `trail` object with `enabled` defaulting to true, `afterR` 1 and `to` breakeven. The catalog marks `trail` optional, so leaving it out still reads as "no trail" while it trails. |

**AI use.** Claude Code ran the commands on both machines, compared the logs and hashes, read the source for the line references, checked each item against open issues and PRs, and drafted this report. Every figure is copied from the console output of these runs.

### Did you use AI during this run?

Yes

### Your first ten minutes in Bytex Studio (optional)

{{PC_STUDIO}}

---
_Generated by [Claude Code](https://claude.ai/code)_
===== BODY END =====

## Placeholder notes

- `{{PC_OS_SHORT}}`: e.g. `11 24H2`. `{{PC_LIVE_45_PASS}}`: live checks passed out of 45.
- `{{PC_TITLE_PLACE}}` and `{{PC_NETWORK}}`: the country matters for geo-blocks (rivals name theirs), but it is personal. Ask Sireadell whether to name the country. If yes: ` from <country>` in the title and e.g. `<country>, home broadband, no VPN or proxy` in the table. If no: empty in the title and e.g. `home broadband, no VPN or proxy` in the table.
- `{{PC_FAMILY_TABLE}}` and `{{PC_VENUE_TABLE}}`: paste the two tables `live-table.ps1` prints for the template run.
- `{{PC_FAILURE_NOTES}}`: one line per failing family: the error and the classification (location refusal / DNS / TLS / timeout / rate limit = network; anything else = possible drift, with a single-test rerun result). "None" if 45/45.
- `{{PC_SLOW_NOTES}}`: families with a check over 60 s and their slowest time; cause known from #3239 (history tests re-list the family) and #946.
- `{{PC_LIVE_WORKED}}`: e.g. "all eight exchanges answered from Nigeria" or "six of eight answered; Binance and Bybit refused the location".
- `{{PC_SUITE_WORKED}}`: " and on Windows" if the Windows suite passed; otherwise delete it and add the failure to Broke.
- `{{PC_BROKE}}`: anything Windows-specific that failed (build, a test, a venue assertion). If nothing, delete the bullet.
- `{{PC_ENV_CHECK}}`: e.g. "after the run, `$env:BYTEX_LIVE_VENUE_TESTS` still printed `1`".
- `{{PC_STUDIO}}`: "Not tried." unless step 7 of PC-STEPS was done.
- `{{PC_GIT_STATUS}}`: "Windows" if step 3's `git status --short` showed the same three folders; otherwise what it showed.
- `{{PC_VSTEST_WARNING}}`: "printed too" or "not printed" (search `logs\08-live-template.log` for VSTEST_ARTIFACTS_DIRECTORY).
- If the Windows fill hash differs from `59881395…`, drop "with identical fills" from the title and rewrite the determinism paragraph with what differed.
- Body length must stay under 65,000 characters.
