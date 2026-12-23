# PC steps: Windows run for the updated run report (#389)

For the Claude Code session on Sireadell's Windows PC. Everything here reads public data only: no keys, no sign-in, no orders. Nothing here posts to GitHub; posting is the last section and needs Sireadell's yes.

Time: about 35-45 minutes, most of it waiting (build 2-8 min, live check 5-12 min twice, offline suite about 15 min).

Use **Windows PowerShell or PowerShell 7**, one window, from start to finish. Copy the two scripts from this folder first:

- `scripts/live-table.ps1` (turns a TRX file into the per-family and per-venue tables)
- `scripts/fill-hash.ps1` (SHA-256 of the `OrderFilled` lines, the same value `grep -F 'OrderFilled(' log | sha256sum` gives on Linux)

Neither script could be run where it was written (no PowerShell there); the Python twin of `live-table.ps1` was tested on a real TRX. If either script errors, fix it in place and say so in the report.

## 0. Set up a clean checkout of 0cc833d

```powershell
$ErrorActionPreference = 'Stop'
$Work = "$env:USERPROFILE\bytex-runreport"          # a NEW folder, not an existing clone
git clone https://github.com/BYTEX-TRADE/bytex.git $Work
Set-Location $Work
git checkout --detach 0cc833dadc17d5e616a2109f1c7f184541184ab8
git rev-parse HEAD                                    # must print 0cc833dadc17d5e616a2109f1c7f184541184ab8
git log -1 --format='%h %ci %s'                       # note it; if main has moved past 0cc833d, also note `git rev-parse origin/main`
New-Item -ItemType Directory -Force logs | Out-Null   # /logs/ is in .gitignore
Copy-Item <path-to>\scripts\*.ps1 .\logs\
Remove-Item Env:BYTEX_LIVE_VENUE_TESTS -ErrorAction SilentlyContinue
$ErrorActionPreference = 'Continue'
```

Helper used by every step (runs through `cmd` so the log is plain bytes, records exit code and wall time):

```powershell
function Run-Step([string]$Name, [string]$Cmd) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  cmd /c "$Cmd > logs\$Name.log 2>&1"
  $code = $LASTEXITCODE; $sw.Stop()
  Add-Content logs\$Name.log ("EXIT=$code WALL={0:N1}s" -f $sw.Elapsed.TotalSeconds)
  Get-Content logs\$Name.log -Tail 14
}
```

## 1. Environment (fill the OS and SDK fields)

```powershell
$os = Get-CimInstance Win32_OperatingSystem
"$($os.Caption) $($os.Version) build $($os.BuildNumber) $($os.OSArchitecture)"
(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion').DisplayVersion   # e.g. 24H2
(Get-CimInstance Win32_Processor | Select-Object -First 1).Name
"{0:N1} GB RAM" -f ((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB)
$PSVersionTable.PSVersion.ToString()
dotnet --version            # paste this exact line into ".NET SDK version"
dotnet --info | Select-Object -First 12
```

Also note the connection type (home broadband / mobile hotspot / VPN; say "no VPN or proxy" only if true) and ask Sireadell whether the report may name the country (see `{{PC_TITLE_PLACE}}` in ENTRY.md).

Placeholders: `{{PC_OS}}`, `{{PC_CPU}}`, `{{PC_RAM}}`, `{{PC_PS}}`, `{{PC_SDK}}`, `{{PC_RUNTIME}}` (Host version from `dotnet --info`), `{{PC_NETWORK}}`.

## 2. Quick start, exactly as the README writes it

```powershell
Run-Step 01-build "dotnet build"
Run-Step 02-ema-run1 "dotnet run --project examples/Bytex.Examples -- backtest-ema-cross"
Run-Step 02-ema-run2 "dotnet run --project examples/Bytex.Examples -- backtest-ema-cross"
powershell -ExecutionPolicy Bypass -File logs\fill-hash.ps1 -Log logs\02-ema-run1.log
powershell -ExecutionPolicy Bypass -File logs\fill-hash.ps1 -Log logs\02-ema-run2.log
Select-String -Path logs\01-build.log -Pattern 'Warning\(s\)|Error\(s\)|Time Elapsed'
```

Expected:

- Build: `0 Warning(s)`, `0 Error(s)`. Record `Time Elapsed` and WALL. If the build fails, the first error is the result; stop and paste it (on Windows 10 a "CET" compiler error means the OS needs the October 2025 cumulative update, see #1243).
- EMA, both runs: `Orders: 178   Positions: 86 (closed 86, open 0)` and `[USDT] start 1,000,000.00  end 997,033.61810062  pnl -2,966.38189938 (-0.30%) ... fees 4,544.11309143`.
- Hash, both runs: `257 OrderFilled lines, sha256 59881395dab529e5292e03ed9d99919bbb61d2d42a107d35f2943cdde8b5ba1a`. If Windows gives a different hash, that is a real finding: keep both logs, diff the `OrderFilled` lines against the Linux ones and report the first line that differs.

Placeholders: `{{PC_BUILD_ELAPSED}}`, `{{PC_BUILD_WALL}}`, `{{PC_EMA_ITER1}}`/`{{PC_EMA_ITER2}}` (the "Iterations: 5000 in X s" figures), `{{PC_EMA_WALL1}}`/`{{PC_EMA_WALL2}}`, `{{PC_HASH1}}`/`{{PC_HASH2}}`, `{{PC_EMA_MATCH}}` ("identical to the Linux figures" or the difference).

## 3. Strategy documents path (README "Command line" + CLI guide)

```powershell
Run-Step 03-documents-examples "dotnet run --project src/Bytex.Cli -- documents examples --out ./documents"
Run-Step 04-documents-validate "dotnet run --project src/Bytex.Cli -- documents validate --document ./documents/ema-cross.json"
Run-Step 05-sample-catalog "dotnet run --project examples/Bytex.Examples -- write-sample-catalog ./catalog 5000"
Run-Step 06-validate-catalog "dotnet run --project src/Bytex.Cli -- documents validate --document ./documents/ema-cross.json --catalog ./catalog"
Run-Step 07-backtest-document "dotnet run --project src/Bytex.Cli -- backtest --config examples/configs/backtest-document.json"
git status --short
```

Expected (same as Linux): three `wrote ./documents/...` lines; `INFO CONTEXT_SKIPPED ...` then `EMA cross: valid (0 warnings)`; `Wrote bx-market:v2/SIM/BTCUSDT and 5000 bars ...`; `EMA cross: valid (0 warnings)`; document backtest `Orders: 173   Positions: 87 (closed 86, open 1)`, `[USDT] ... end 968,236.56759607  pnl -3,001.37740393 (-0.30%)`, `[BTC] start 10.00  end 10.50  pnl 0.00 (5.00%)`. `git status --short` shows `?? catalog/`, `?? documents/`, `?? reports/`.

Placeholder: `{{PC_DOCS_MATCH}}` ("same output as Linux" or the difference).

## 4. Live venue check, the template's PowerShell form

This is the part rivals differ on. Run the template command unchanged, adding only loggers (they do not change which tests run):

```powershell
$env:BYTEX_LIVE_VENUE_TESTS = '1'
Run-Step 08-live-template "dotnet test tests/Bytex.Adapters.Tests --filter `"FullyQualifiedName~Live`" --logger `"console;verbosity=normal`" --logger `"trx;LogFileName=live-template.trx`" --results-directory logs\live-template"
Select-String -Path logs\08-live-template.log -Pattern 'Total tests|Passed:|Failed:|Skipped:|Total time|Test Run'
powershell -ExecutionPolicy Bypass -File logs\live-table.ps1 -Trx logs\live-template\live-template.trx | Tee-Object logs\live-template-table.md
```

Then the 45 checks alone, as a second pass (this also shows whether failures repeat):

```powershell
Run-Step 09-live-scoped "dotnet test tests/Bytex.Adapters.Tests --no-build --filter `"FullyQualifiedName~Bytex.Adapters.Tests.Live.`" --logger `"console;verbosity=normal`" --logger `"trx;LogFileName=live-scoped.trx`" --results-directory logs\live-scoped"
powershell -ExecutionPolicy Bypass -File logs\live-table.ps1 -Trx logs\live-scoped\live-scoped.trx | Tee-Object logs\live-scoped-table.md
```

Then show the session-variable point and clear it:

```powershell
"BYTEX_LIVE_VENUE_TESTS is still '$env:BYTEX_LIVE_VENUE_TESTS' in this window"   # expected: '1'
Remove-Item Env:BYTEX_LIVE_VENUE_TESTS
```

What to capture:

- Template run: `Total tests` (expected 72), passed, failed, skipped, `Total time`, WALL, and the first line of the table script ("Selected 72 tests: 45 live venue checks ..., 27 other tests ..."). Expected: the 27 other tests all pass.
- The per-family table (17 rows) and per-venue table (8 rows) from the template run go into the report as they are. Add the scoped run's live passed/failed and WALL in one line.
- For every failing family: the error text from the table. Classify it honestly: an HTTP 451 or 403 naming a "restricted location" or "country", KuCoin 400302, DNS failure, TLS EOF or timeout is the network or the venue refusing this location, not an engine defect. A failure that is none of these (for example an assertion about a field, `Assert.`, a parse error, a wrong bar count) is a possible adapter or recording drift: keep the full error and stack, run that one test again alone with `--filter "FullyQualifiedName~<family>"`, and report both runs.
- Slow families: note any family whose slowest check is over 60 s (Bitget USDT usually is; see #3239, #946).

Placeholders: `{{PC_LIVE_TOTAL}}`, `{{PC_LIVE_TPASS}}`, `{{PC_LIVE_TFAIL}}`, `{{PC_LIVE_TTIME}}`, `{{PC_LIVE_TWALL}}`, `{{PC_LIVE_45_PASS}}`, `{{PC_LIVE_45_FAIL}}`, `{{PC_LIVE_OTHER}}` (e.g. "27/27 passed"), `{{PC_SCOPED_PASS}}`, `{{PC_SCOPED_FAIL}}`, `{{PC_SCOPED_WALL}}`, `{{PC_FAMILY_TABLE}}`, `{{PC_VENUE_TABLE}}`, `{{PC_FAILURE_NOTES}}`, `{{PC_SLOW_NOTES}}`.

## 5. The log for the "Live venue test log" field

GitHub issue bodies stop at 65,536 characters. Make a trimmed log that keeps every live-check result line, every error message, and the summary:

```powershell
$keep = Select-String -Path logs\08-live-template.log -Pattern 'Test run for|xUnit.net VSTest Adapter|^\s+(Passed|Failed|Skipped) Bytex\.Adapters\.Tests\.Live\.|Error Message:|Exception :|returned \d{3}|Total tests|Passed:|Failed:|Skipped:|Total time|Test Run (Successful|Failed)' |
  ForEach-Object { $_.Line -replace [regex]::Escape($Work), '<repo>' }
$keep | Set-Content -Encoding utf8 logs\live-template-trimmed.log
(Get-Content -Raw logs\live-template-trimmed.log).Length    # aim for under 25,000 characters
```

If it is still too long (many failures), keep only the first `Error Message` block per family. Paste it into `{{PC_LIVE_LOG}}` inside the `<details>` block.

## 6. Offline suite on Windows (recommended)

```powershell
Remove-Item Env:BYTEX_LIVE_VENUE_TESTS -ErrorAction SilentlyContinue
Run-Step 10-full-suite "dotnet test"
Select-String -Path logs\10-full-suite.log -Pattern '^(Passed|Failed)!'
```

Placeholder `{{PC_SUITE_LINES}}`: the eight `Passed!/Failed!` lines plus WALL. Any failure: paste the test name and error, and say whether it repeats when that project is run alone.

## 7. Optional: Bytex Studio

Skip unless Sireadell wants to. If tried, do only what needs no account and no sign-in: install from the official BYTEX site, open it, try the sample data and one template, and note where it stops (#3239 found Windows 1.2.2 stops at `lease_required`). Creating an account or signing in is Sireadell's own step. Replace the Studio field with what happened; otherwise leave "Not tried".

## 8. Fill in ENTRY.md and post (only with Sireadell's yes)

1. Read the "Placeholder notes" at the end of ENTRY.md. Copy the body from ENTRY.md (between the two `=====` markers, not the markers themselves) to `logs\389-body.md` and replace every `{{...}}` placeholder with the values above. Delete any sentence whose placeholder you could not fill, rather than leaving a guess. Search for `{{` at the end: there must be none.
2. If a PC result contradicts a sentence in ENTRY.md (for example a different hash, or a venue failing with an assertion), change that sentence to match what happened.
3. Check the length: `(Get-Content -Raw logs\389-body.md).Length` must be under 65,000.
4. Show Sireadell the final title and body. On their yes, and only then:

```powershell
gh issue edit 389 --repo BYTEX-TRADE/bytex --title "<title from ENTRY.md, filled in>" --body-file logs\389-body.md
```

This edits the existing report (one report per person; a new issue would be a duplicate). Do not open a new issue and do not comment.
