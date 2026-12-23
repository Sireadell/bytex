# PC steps: community strategy track

For the Claude Code session on Sireadell's Windows PC (PowerShell, .NET 10 SDK, git). Two jobs:

- **A.** Get the three branches onto the PC and post them (every GitHub post needs Sireadell's yes first).
- **B.** Run the pre-registered real-data check for the new entry, which needs `data.binance.vision` (blocked in the
  cloud). **Do A for the new entry first, then B.** The README promises that the real-data configuration was frozen
  before any real candle was read; pushing it before the run is what makes that checkable from the PR's history.

Work from a clone of `github.com/Sireadell/bytex` with `upstream` = `github.com/BYTEX-TRADE/bytex`. Paths below are
relative to the repository root. `patches/` is the folder beside this file.

## A. Branches

```powershell
git fetch upstream
git fetch origin   # the fork

# New entry, on upstream main (must be 0cc833d or later)
git checkout -b sireadell-drawdown-floor upstream/main
git am <path-to>/patches/new-drawdown-floor/0001-*.patch

# #387: the PR branch plus the 1.0.1 rerun plus the new commit
git checkout -b sireadell-round-number-bid origin/sireadell-round-number-bid
git am <path-to>/patches/387-round-number-bid/*.patch

# #388: same shape
git checkout -b sireadell-quiet-market-grid origin/sireadell-quiet-market-grid
git am <path-to>/patches/388-quiet-market-grid/*.patch
```

`git log --oneline -3` on each must show the commit subjects from the patch files. If a local branch of that name
already exists, check it is at the fork's commit first (`git log -1`), or use another local name.

Quick check before posting (new entry):

```powershell
git checkout sireadell-drawdown-floor
dotnet test examples/community/sireadell-drawdown-floor/tests -c Release
```

Expect `Passed! - Failed: 0, Passed: 27`.

Then, with Sireadell's yes for each:

1. `git push origin sireadell-drawdown-floor`, open a PR to `BYTEX-TRADE/bytex:main` with the title and body in
   ENTRY.md section 1.
2. `git push origin sireadell-round-number-bid` (fast-forward of PR #387), then replace #387's description with
   ENTRY.md section 2.
3. `git push origin sireadell-quiet-market-grid` (fast-forward of PR #388), then replace #388's description with
   ENTRY.md section 3.

Each push is a fast-forward; if git asks for `--force`, stop: the fork has moved and the branches need a look.

## B. Real-data check (new entry)

About 107 small downloads (a few MB in total) and 5 to 15 minutes of runs.

### B1. Confirm the frozen files are untouched

```powershell
git checkout sireadell-drawdown-floor
Get-Content examples/community/sireadell-drawdown-floor/evidence/real/FROZEN.sha256 | ForEach-Object {
  $hash, $path = $_ -split '  ', 2
  $actual = (Get-FileHash $path -Algorithm SHA256).Hash.ToLower()
  if ($actual -eq $hash) { "OK  $path" } else { "MISMATCH  $path" }
}
```

All nine lines must say `OK`. A `MISMATCH` means the file changed (or was checked out with CRLF line endings; the
folder's `.gitattributes` asks for LF). Stop and report it; do not edit the hashes.

### B2. Build, download and import

```powershell
dotnet build examples/community/sireadell-drawdown-floor/strategy -c Release -o ./data/drawdown-floor/plugins/drawdown-floor
dotnet run --project examples/community/sireadell-drawdown-floor/tool -c Release -- binance --out ./data/drawdown-floor/binance --catalog ./data/drawdown-floor/catalog-binance --from 2018-01 --to 2026-11
```

`./data/` is ignored by git. The importer downloads each `BTCUSDT-1h-YYYY-MM.zip` and its `.CHECKSUM` from
`https://data.binance.vision/data/spot/monthly/klines/BTCUSDT/1h/`, refuses any file whose SHA-256 differs from
Binance's, and prints three lines. Expect:

- `107 monthly files verified against Binance's SHA-256; about 78,000 hourly candles from 2018-01-01 01:00 to 2026-12-01 00:00 ...; N gaps`
  (Binance's archive has a few known outages, so N need not be 0; copy the line as printed).
- `candle fingerprint (SHA-256 ...): <64 hex>`: copy it.
- the manifest path `./data/drawdown-floor/binance/data.sha256`.

If a month returns 404 (for example November 2026 not yet published) or the network fails, stop and report the
exact error. Do not change `--from`/`--to` or the configurations to get round it.

### B3. Run the frozen configurations

```powershell
dotnet run --project src/Bytex.Cli -c Release -- --log-level Warning --plugins ./data/drawdown-floor/plugins backtest --config examples/community/sireadell-drawdown-floor/evidence/real/binance-full.json
dotnet run --project src/Bytex.Cli -c Release -- --log-level Warning --plugins ./data/drawdown-floor/plugins backtest --config examples/community/sireadell-drawdown-floor/evidence/real/binance-years.json
```

They write `./data/drawdown-floor/reports/binance/binance-full_USDT.csv` (5 runs) and `binance-years_USDT.csv`
(36 runs: 9 years x 4 rules), plus one folder per run. In `binance-full`, the runs are, in order:
`-000` floor rule (submitted), `-001` constant 40 %, `-002` buy 40 % and hold, `-003` buy 95 % and hold,
`-004` floor rule with a 5 % band. Both tables must end with `0 failed`.

### B4. Check and summarise

```powershell
$tool = "examples/community/sireadell-drawdown-floor/tool"
$cs = "bx-candle:v2/BINANCE/BTCUSDT/hour/1/last/provider"
$r = "./data/drawdown-floor/reports/binance"
dotnet run --project $tool -c Release -- check --result "$r/sireadell-drawdown-floor-binance-000/result.json" --catalog ./data/drawdown-floor/catalog-binance --candle-series $cs --floor 0.90 --window-days 30 --tolerance 0.02 | Tee-Object ./data/drawdown-floor/check-000.txt
dotnet run --project $tool -c Release -- check --result "$r/sireadell-drawdown-floor-binance-004/result.json" --catalog ./data/drawdown-floor/catalog-binance --candle-series $cs --floor 0.90 --window-days 30 --tolerance 0.02 | Tee-Object ./data/drawdown-floor/check-004.txt
dotnet run --project $tool -c Release -- summary --batch "$r/binance-full_USDT.csv"
dotnet run --project $tool -c Release -- summary --batch "$r/binance-years_USDT.csv"
0..4 | ForEach-Object { $j = Get-Content ("$r/sireadell-drawdown-floor-binance-{0:000}/result.json" -f $_) -Raw | ConvertFrom-Json; $c = $j.currencies | Where-Object currency -eq 'USDT'; "{0:000} fills {1} fees {2} pnl {3} maxDD% {4}" -f $_, $j.fills.Count, $c.totalCommissions, $c.totalPnl, $c.maxDrawdownPercent }
```

The `check` exit code is non-zero when a line says FAIL; that is a result, not an error. Keep the output either way.

### B5. Judge the pre-registered criteria (as written in the README, no other)

1. **The promise:** `check-000.txt` line `floor:` says PASS (lowest hourly close equity / best of the previous 30
   days at least 0.88).
2. **The point of the rule:** `MaxDrawdownPercent` of run `-000` is less than half that of run `-001` in
   `binance-full_USDT.csv`.
3. **Reported whatever they are:** return, maximum drawdown and fees of all five full-period runs, and the
   year-by-year table.

Do not change any parameter, configuration or code and rerun because a figure looks bad. If a criterion fails, it is
reported as failed.

### B6. Commit the evidence and update the README

```powershell
$e = "examples/community/sireadell-drawdown-floor/evidence/real"
Copy-Item "$r/binance-full_USDT.csv", "$r/binance-years_USDT.csv" $e
Copy-Item ./data/drawdown-floor/binance/data.sha256 $e
Copy-Item ./data/drawdown-floor/check-000.txt, ./data/drawdown-floor/check-004.txt $e
```

Do not commit the per-run `result.json` files (each is about 20 MB of hourly equity points). In
`examples/community/sireadell-drawdown-floor/README.md`, section "Real data: a check frozen before the data was read":

- Replace the paragraph that starts `**Status: not yet run.**` with: the date and machine it ran on (Windows version,
  `dotnet --version`), the importer's first two lines as printed (file count, candle count, period, gaps, fingerprint),
  a table of the five full-period runs (return, maximum drawdown, fees, fills) from B4, the year-by-year table
  (floor rule against the three controls, return and maximum drawdown per year), and one line per criterion saying
  PASSED or FAILED with the figure that decides it.
- Add the five new files to the Files table (`evidence/real/*_USDT.csv`, `data.sha256`, `check-*.txt`).
- Change nothing else in the README, and never edit `FROZEN.sha256` or the frozen files.

Plain language, figures as printed, no claim beyond what the tables show. Then:

```powershell
dotnet test examples/community/sireadell-drawdown-floor/tests -c Release
git add examples/community/sireadell-drawdown-floor
git -c user.name=Sireadell -c user.email=Sireadell@users.noreply.github.com commit -m "docs(community): add the pre-registered Binance BTCUSDT 1h results to sireadell-drawdown-floor" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

With Sireadell's yes: `git push origin sireadell-drawdown-floor`, then update the PR description's
"Real data, pre-registered" paragraph to the result (one or two sentences and the criteria verdicts) and change the
title's "pre-registered real-data check" to "pre-registered Binance BTCUSDT 1h results".

### What to paste back to the cloud session

The importer's three lines, the two `check` outputs, both `summary` outputs, the five `fills/fees/pnl/maxDD` lines,
the verdict on each criterion, the commit id, and any error exactly as printed.
