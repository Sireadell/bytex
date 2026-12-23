# ENTRY: Bybit sandbox PR (Sireadell's sandbox claim)

- Repo / base: `BYTEX-TRADE/bytex` `main`
- Head: `Sireadell:sireadell-sandbox-bybit` (local commit `a48203d` on the build machine, base `0cc833d`;
  on the PC it is recreated with `git am`, so the hash will differ)
- Files: `examples/configs/sandbox-bybit-ema-cross.json`, `docs/integrations/bybit.md`
  (+ `examples/configs/sandbox-bybit-ema-cross.log.txt` only if the body is too long, PC-STEPS step 8)
- Post only after PC-STEPS step 7 passes and Sireadell says yes. Fill every `{{...}}`; delete any optional block
  you have nothing for. The body must stay under 65,000 characters.

## Title

```
feat(configs): add a Bybit BTCUSDT spot sandbox configuration, with a complete 3-hour live run
```

(If the run was shorter than 3 h, put its real length in the title, e.g. "with a complete 2-hour live run".)

## Body (paste from the line below to the end)

---

## What and why

Exchange sandbox track, **Bybit** ([`.github/hackathon/issues/sandbox-bybit.md`](https://github.com/BYTEX-TRADE/bytex/blob/main/.github/hackathon/issues/sandbox-bybit.md)).

- **`examples/configs/sandbox-bybit-ema-cross.json`**: the KuCoin starter with only what the issue asks for changed.
  `tradingRuntime.environment` is `sandbox`; data factory and client `BYBIT` with `"productType": "spot"`;
  `instrumentProvider.loadIds` and the strategy's `marketKey` are `bx-market:v2/BYBIT/BTCUSDT`; `candleSeries` is
  `bx-candle:v2/BYBIT/BTCUSDT/minute/1/last/computed` (one-minute candles computed from public trades); `SANDBOX` is
  the only execution factory, venue `BYBIT`, a cash account with `100000 USDT` and `1 BTC`. EmaCross 5/13, 0.01 BTC,
  as in the starter. No credentials anywhere.
- **`docs/integrations/bybit.md`**: a short *Paper trading* section naming the file, as the KuCoin and OKX guides do.
  `ShippedArtifactsTests.Every_example_configuration_is_named_by_the_documentation_that_walks_through_it` requires
  this of every example configuration; without it that test fails on this branch.

## The run

{{START_DATE}}, **{{START_HHMMSS}} to {{END_HHMMSS}} UTC ({{LENGTH}})**, Windows {{WINDOWS_VERSION}}, .NET SDK {{SDK}},
commit `{{COMMIT_SHORT}}` on `{{BASE_SHORT}}`, {{OPTIONAL: country, only if Sireadell wants it public}} no VPN, no API key. Clock offset to time.windows.com
before the run: {{CLOCK_OFFSET}}.

The issue's command, with only `--duration` added so the node stops itself and returns an exit code:

```sh
dotnet build examples/Bytex.Examples
mkdir plugins
cp examples/Bytex.Examples/bin/Debug/net10.0/Bytex.Examples.dll plugins/
dotnet run --project src/Bytex.Cli -- --plugins ./plugins run --config examples/configs/sandbox-bybit-ema-cross.json --duration 03:00:00
```

Standard output went to a file unchanged (the CLI writes the UTC `HH:mm:ss.fff` timestamps itself); standard error
was {{ERR_STATE: "empty" | describe}}. Exit code **{{EXIT_CODE}}**.

| Run at a glance | |
|---|---|
| Start / end (UTC) | {{START_HHMMSS}} / {{END_HHMMSS}} |
| Heartbeats | {{HB_COUNT}}, every one with a positive data count; longest gap {{HB_GAP}} s |
| Public data messages at the last heartbeat | {{DATA_LAST}} (about {{DATA_RATE}} a second) |
| Orders / fills | {{ORDERS}} submitted, {{ORDERS}} filled, 0 rejected / {{FILLS}} fills |
| Complete round trips | {{TRIPS}}, the last {{closed by a crossover | closed by the strategy's own stop}}; flat at the end |
| Fills inside Bybit's own 1-minute range | {{INSIDE}} of {{FILLS}} |
| EMA orders rebuilt from Bybit's candles | {{MATCHED}} of {{PREDICTED}} sent by the node in the same minute |
| Reconnects | {{RECONNECTS}} |
| warn / fail lines | {{WARN}} / {{FAIL}} |
| Stop | `Trading node SANDBOX-001 stopped`, exit code {{EXIT_CODE}} |

### Each requirement of the issue, from the log

{{PASTE the "Issue requirements, checked against the log" table from bybit-report.md}}

### Heartbeats

{{PASTE the "Heartbeats (every 15 minutes, and the last)" table from bybit-report.md}}

### Every fill, checked against Bybit

Afterwards I fetched Bybit's public one-minute candles for the run (`GET /v5/market/kline?category=spot&symbol=BTCUSDT&interval=1`,
nothing from this node) and put each fill next to that minute's traded range.

{{PASTE the "Fills, checked against BYBIT's own public 1-minute candles" table and its one-line count}}

{{IF any fill is outside: one or two sentences per fill saying by how much and the likely reason (a market order sent
as a minute opens fills against the book, which can sit a tick outside the last minute's trades). Do not remove it.}}

### The strategy's orders, rebuilt from Bybit's own candles

{{PASTE the "EMA 5/13 crossover rebuilt from BYBIT's own candles" section from bybit-report.md}}

### Simulated account

{{PASTE the "Simulated account" tables from bybit-report.md}}

The run shows that the public Bybit feed, the computed candles and the sandbox venue work together. It says nothing
about whether the strategy makes money.

{{IF reconnects: ### Connection events + the list from bybit-report.md, and one sentence on how long data stopped}}

{{OPTIONAL, if step 5's Ctrl+C run was done:
### Manual stop with the issue's exact command
The same command without `--duration`, {{N}} minutes, stopped with one Ctrl+C:
```text
{{last 15 lines of bybit-ctrlc.log}}
```
}}

<details><summary>{{"Complete log" | "Log: every line except {{K}} of {{N}} heartbeats; the complete log is examples/configs/sandbox-bybit-ema-cross.log.txt"}} ({{LINES}} lines)</summary>

```text
{{PASTE bybit-run.body.log}}
```

</details>

## Tests

- `dotnet test tests/Bytex.Cli.Tests -m:1 --filter "FullyQualifiedName~ShippedExample|FullyQualifiedName~UnknownConfigSetting|FullyQualifiedName~ShippedArtifacts"`:
  **{{N_PASSED}} passed, 0 failed** on Windows (loads this file through the CLI's strict reader, refuses unknown
  settings, and checks the documentation names it). The whole `Bytex.Cli.Tests` project also passed on Linux,
  352 of 352, on `0cc833d` with this commit.

- [ ] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [x] Not applicable (documentation, comments, build scripts only), because: an example configuration and a docs
  paragraph; the existing shipped-example and shipped-artifact tests cover the file.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching): no engine change
- [x] No `double`/`float` arithmetic on prices, quantities or balances: no code change
- [ ] Public contract or architectural change has a note under `docs/design/`: no such change
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`: none

AI use: prepared, run and checked with Claude Code; the run is a real run on my PC against Bybit's public feed.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
