# PC steps: Bybit sandbox entry (Windows, PowerShell, .NET 10 SDK, git)

Everything here runs on Sireadell's PC, because Bybit is blocked from the build machine. A Claude Code
session on the PC can do steps 1-4 and 6-8; step 5 (the long run) must run in its **own PowerShell window**,
because a Claude Code background command is stopped after at most 2 hours.

Nothing is posted until step 9, and step 9 waits for Sireadell's yes. The first sandbox PR is the claim and
cannot be changed, so do not open any sandbox PR before the checks in step 7 pass.

Files from the project folder `bytex/tracks/sandbox/` that this needs (download them to the PC):

| File | Put it at |
|---|---|
| `0001-feat-configs-add-a-Bybit-BTCUSDT-spot-sandbox-config.patch` | `C:\bytex-runs\` |
| `run-bybit-sandbox.ps1` | `C:\bytex-runs\` |
| `tools\SandboxReport\` (Program.cs, SandboxReport.csproj, Directory.Build.props, Directory.Build.targets, Directory.Packages.props) | `C:\bytex-runs\SandboxReport\` (outside the repository) |
| `ENTRY.md` | anywhere; it is the PR title and body template |

If the patch file cannot be downloaded, the two changed files are reproduced at the end of this document.

## 0. Can this PC reach Bybit? (2 minutes, before anything else)

```powershell
(Invoke-RestMethod "https://api.bybit.com/v5/market/instruments-info?category=spot&symbol=BTCUSDT").retCode
(Invoke-RestMethod "https://api.bybit.com/v5/market/kline?category=spot&symbol=BTCUSDT&interval=1&limit=2").result.list
```

The first line must print `0`; the second, two rows of numbers. If either fails (403, "CloudFront", timeout),
**stop and post nothing**: the entry needs another exchange (Hyperliquid is the fallback) and the claim is only
made by posting.

## 1. Branch

From your bytex clone (adjust the path). `upstream` is BYTEX-TRADE/bytex; add it if it is missing.

```powershell
cd C:\src\bytex
git remote -v                       # need: upstream = https://github.com/BYTEX-TRADE/bytex.git, fork = your fork
git remote add upstream https://github.com/BYTEX-TRADE/bytex.git   # only if missing
git fetch upstream main
git status --short                  # must be empty; commit or move your own changes first
git switch -c sireadell-sandbox-bybit upstream/main
git -c user.name=Sireadell -c user.email=Sireadell@users.noreply.github.com am C:\bytex-runs\0001-feat-configs-add-a-Bybit-BTCUSDT-spot-sandbox-config.patch
git log --oneline -2                # top: "feat(configs): add a Bybit BTCUSDT spot sandbox configuration"
git show --stat HEAD                # exactly 2 files: docs/integrations/bybit.md, examples/configs/sandbox-bybit-ema-cross.json
```

The patch was made on upstream `0cc833d`. If `git am` fails because main moved, run `git am --abort`,
then `git switch -c sireadell-sandbox-bybit 0cc833d` and apply it again.

## 2. Build, test, plugin

```powershell
dotnet build examples/Bytex.Examples
dotnet build src/Bytex.Cli
dotnet test tests/Bytex.Cli.Tests -m:1 --filter "FullyQualifiedName~ShippedExample|FullyQualifiedName~UnknownConfigSetting|FullyQualifiedName~ShippedArtifacts"
New-Item -ItemType Directory -Force plugins | Out-Null
Copy-Item examples\Bytex.Examples\bin\Debug\net10.0\Bytex.Examples.dll plugins\ -Force
```

The test line must end `Passed!  - Failed: 0, Passed: 40` (40 on `0cc833d`; the count can grow if main moved,
failures must be 0). On the build machine the whole `Bytex.Cli.Tests` project passed, 352 of 352.
`plugins\` is not ignored by git: never `git add -A` or `git add .` on this branch.

## 3. Two-minute smoke run (the issue's command, stopped after 2 minutes)

```powershell
dotnet run --project src/Bytex.Cli -- --plugins ./plugins run --config examples/configs/sandbox-bybit-ema-cross.json --duration 00:02:00
```

Must show, in this order: `Registered data client BYBIT`, `Registered execution client BYBIT-SANDBOX for BYBIT`,
`Starting trading node SANDBOX-001 (Sandbox)`, `WebSocket connected to wss://stream.bybit.com/v5/public/spot`,
`Asked BYBIT for the book of bx-market:v2/BYBIT/BTCUSDT`, `Initialized account CashAccount(id=BYBIT-SANDBOX ... 100000.00000000 USDT, 1.00000000 BTC])`,
one or two `Heartbeat: ... data N` lines with N above 0, then `Trading node SANDBOX-001 stopped`.
If instead it shows `failed to start` or `HttpRequestException`, go back to step 0.

## 4. Before the long run

- Clock: `w32tm /stripchart /computer:time.windows.com /samples:5 /dataonly`. Note the offset (for example
  `-0.0123456s`). Fills are checked against Bybit's minutes, so an offset above 1 s is worth fixing first
  (Settings > Time & language > Date & time > Sync now).
- Keep the PC awake and online for 3 h 10 min: plugged in, sleep set to Never for the run (Settings > System >
  Power), no Windows Update restart pending, a stable connection (no VPN switching). A sleep shows up as a gap
  between heartbeats and weakens the entry.
- Pick a start time at least 3 h 15 min before you need the PC. Any UTC time works; the report tool handles a run
  that crosses midnight UTC.

## 5. The long run: 3 hours, in its own window

```powershell
cd C:\src\bytex      # the clone, on sireadell-sandbox-bybit, with plugins\Bytex.Examples.dll in place
Start-Process powershell -ArgumentList '-NoExit','-ExecutionPolicy','Bypass','-File','C:\bytex-runs\run-bybit-sandbox.ps1','-Duration','03:00:00'
```

That window runs the issue's command with only `--duration 03:00:00` added, so the node stops itself cleanly and
returns an exit code. It writes, outside the repository, in `C:\bytex-runs\bybit\`:

- `bybit-run.log` the complete console log (UTC timestamps, `HH:mm:ss.fff`, written by the CLI itself),
- `bybit-run.err` standard error (should stay empty),
- `bybit-meta.txt` start/end UTC, branch, commit, base commit, SDK, OS, exact command, exit code.

The window prints the newest log line once a minute. To watch the full log from another window:
`Get-Content C:\bytex-runs\bybit\bybit-run.log -Wait -Tail 20`.

Do not close the window or press Ctrl+C during the run. If you must stop early, press Ctrl+C **once** in that
window and wait until the log ends with `Trading node SANDBOX-001 stopped` (the node then closes its position
and stops cleanly); a run stopped this way has no exit code in `bybit-meta.txt`.

Optional, adds weight: after the long run, a 10-minute run with the issue's **exact** command and no `--duration`,
stopped with one Ctrl+C, shows that a manual stop is clean too:

```powershell
cmd /c "dotnet run --project src/Bytex.Cli -- --plugins ./plugins run --config examples/configs/sandbox-bybit-ema-cross.json > C:\bytex-runs\bybit\bybit-ctrlc.log 2>&1"
```

Press Ctrl+C once after about 10 minutes and wait for the prompt to come back (cmd hands the redirect to the
node itself, so its last lines are still written). The file must end with `Stopping trading node SANDBOX-001`
... `Trading node SANDBOX-001 stopped`; keep its last 15 lines for the PR.

## 6. Report

```powershell
$m = Get-Content C:\bytex-runs\bybit\bybit-meta.txt | ConvertFrom-StringData
$date = $m.start_utc.Substring(0,10)
dotnet run --project C:\bytex-runs\SandboxReport -- --log C:\bytex-runs\bybit\bybit-run.log --date $date `
  --fetch --save-klines C:\bytex-runs\bybit\bybit-klines.json --exit-code $m.exit_code `
  --out C:\bytex-runs\bybit\bybit-report.md --trim C:\bytex-runs\bybit\bybit-run.body.log --trim-budget 40000
$LASTEXITCODE
```

The tool reads only the log and Bybit's public kline endpoint (no key). It writes `bybit-report.md`: run summary,
issue-requirement table (each row quotes the log line that meets it), heartbeats every 15 minutes, every fill
next to Bybit's own low-high for that minute, the EMA 5/13 orders rebuilt from Bybit's candles and compared with
the node's, the simulated account and each round trip, and any reconnects. It prints `0` when every requirement
row is met, `3` when one is not. `bybit-run.body.log` is the log for the PR body: the complete log if it fits in
40,000 characters, otherwise every line except some heartbeats (it says how many it kept).

## 7. Gate: what must be true before posting

All of these, read from `bybit-report.md`, `bybit-meta.txt` and `bybit-run.err`:

1. The tool printed `0` (every requirement row says yes), and `exit_code=0`.
2. Length at least 2 h (target 3 h), and the longest gap between heartbeats under 90 s (no sleep, no stall).
3. At least 120 heartbeats, every one with a positive data count, the count never going backwards.
4. At least 2 complete round trips. Fewer: run step 5 again (rename the old folder first); EMA 5/13 on one-minute
   bars normally crosses several times an hour.
5. Every fill price inside Bybit's low-high for its minute, or within a few USDT of it with the reason visible
   (a market order at a minute's open can take the first price of the next trade). Write down any that are
   outside; do not drop them from the PR.
6. `bybit-run.err` is empty, there are no `fail:` lines, and `Trading node SANDBOX-001 stopped` is the last node
   line. Reconnects are fine; the report lists them and the PR says so.
7. Nothing private in the log: `Select-String C:\bytex-runs\bybit\bybit-run.log -Pattern 'Users\\','@','apiKey'`
   prints nothing. (A clean run never prints paths or keys; a stack trace would, and a run with one fails gate 6.)

If a gate fails and a rerun does not fix it, post nothing and report back what the log shows.

## 8. Fill in the PR body

Open `ENTRY.md`, copy the body into `C:\bytex-runs\bybit\pr-body.md` and replace every `{{...}}` from
`bybit-meta.txt`, `bybit-report.md`, `bybit-run.body.log` and the clock offset. Then:

```powershell
(Get-Content C:\bytex-runs\bybit\pr-body.md -Raw).Length    # must be below 65000
Select-String C:\bytex-runs\bybit\pr-body.md -Pattern '\{\{'  # must print nothing
```

If the body is over 65,000 characters even with the trimmed log, commit the complete log on the branch and keep
the trimmed one in the body:

```powershell
Copy-Item C:\bytex-runs\bybit\bybit-run.log examples\configs\sandbox-bybit-ema-cross.log.txt
git add examples/configs/sandbox-bybit-ema-cross.log.txt
git -c user.name=Sireadell -c user.email=Sireadell@users.noreply.github.com commit -m "docs(configs): add the complete log of the 3-hour Bybit sandbox run" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
dotnet test tests/Bytex.Cli.Tests -m:1 --filter "FullyQualifiedName~ShippedArtifacts"   # still 0 failures
```

## 9. Post (only after Sireadell says yes to the title and body)

Show Sireadell the title, the filled body and `git show --stat HEAD` first. On their yes:

```powershell
git status --short          # must not list anything to commit; plugins\ untracked is fine, never add it
git push fork sireadell-sandbox-bybit
gh pr create --repo BYTEX-TRADE/bytex --base main --head Sireadell:sireadell-sandbox-bybit `
  --title "feat(configs): add a Bybit BTCUSDT spot sandbox configuration, with a complete 3-hour live run" `
  --body-file C:\bytex-runs\bybit\pr-body.md
```

Then open the PR page once and check that the `<details>` log expands and the tables render.
This PR is the Bybit sandbox claim. Do not open a second sandbox PR for any exchange.

---

## Appendix: the two changed files, if the patch cannot be used

`examples/configs/sandbox-bybit-ema-cross.json` (2-space indent, newline at end, as the KuCoin starter):

```json
{
  "tradingRuntime": {
    "moduleHostId": "SANDBOX-001",
    "environment": "sandbox",
    "loadState": false,
    "saveState": false
  },
  "dataClients": [
    {
      "factory": "BYBIT",
      "clientId": "BYBIT",
      "config": {
        "productType": "spot",
        "instrumentProvider": {
          "loadIds": [
            "bx-market:v2/BYBIT/BTCUSDT"
          ]
        }
      }
    }
  ],
  "executionClients": [
    {
      "factory": "SANDBOX",
      "clientId": "BYBIT-SANDBOX",
      "config": {
        "venue": "BYBIT",
        "accountType": "cash",
        "startingBalances": [
          "100000 USDT",
          "1 BTC"
        ]
      }
    }
  ],
  "strategies": [
    {
      "providerId": "bytex.importable",
      "name": "Bytex.Examples.Strategies.EmaCross",
      "payload": {
        "strategyId": "EmaCross-001",
        "marketKey": "bx-market:v2/BYBIT/BTCUSDT",
        "candleSeries": "bx-candle:v2/BYBIT/BTCUSDT/minute/1/last/computed",
        "fastPeriod": 5,
        "slowPeriod": 13,
        "tradeSize": 0.01
      }
    }
  ],
  "reconcileOnStart": false,
  "cancelOrdersOnStop": true,
  "closePositionsOnStop": false,
  "heartbeatInterval": "00:01:00"
}
```

`docs/integrations/bybit.md`: insert after the paragraph that ends "Left unset, no such header is sent." and
before `## Data`:

```markdown
## Paper trading

Use the sandbox execution client with the Bybit data client for paper trading:
`examples/configs/sandbox-bybit-ema-cross.json` is that node on public BTCUSDT
spot data, ready to run with `bytex run --config`. No key is needed. Its
strategy reads computed one-minute bars, built from the `publicTrade` stream,
and the sandbox venue fills against the book the same client streams.
```

Commit message (author Sireadell): `feat(configs): add a Bybit BTCUSDT spot sandbox configuration`, body as in the
patch, ending with a blank line and `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
