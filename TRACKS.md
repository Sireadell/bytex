> SUPERSEDED Dec 23: use tracks/README.md. Do not run section 2 (OKX); the sandbox entry is now Bybit.

# Hackathon tracks: where Sireadell stands (Dec 22, 2026)

Rules: https://dorahacks.io/hackathon/bytex-trading-engine/detail and .github/hackathon/README.md on main.
Paid places in each track go to the strongest accepted submissions (labels: `shortlisted`, then `bounty-accepted`).

| Track | Rule | Sireadell's entry | Status |
| --- | --- | --- | --- |
| Run report ($5, 40 places, one per person) | Run report issue template | #389 | Entered (Dec 13, on a0e400c) |
| Community strategy ($50, 15 places) | PR to examples/community/<handle>-<name>/ with README, strategy.json, backtest.json, result.json | #387 round-number-bid, #388 quiet-market-grid | Entered; refresh both for Engine 1.0.1 (below) |
| Indicator ($50, 4 places, one per person) | One of the 8 starter indicators, class + independent test + docs line | #3229 Choppiness Index | Entered |
| Exchange sandbox ($20, 6 places, one per person) | Sandbox config for OKX/Bybit/Kraken/Bitget/Gate/Hyperliquid, run on live prices, PR with config and the run log | none yet | Ready: branch sireadell-sandbox-okx, needs a live run on the PC |

## 1. Strategy refresh (Engine 1.0.1)

Rerunning both strategies on main 9a6856b (Engine 1.0.1): round-number-bid figures are unchanged, but its result.json differs from the 1.0.1 output; quiet-market-grid changed (741 orders instead of 742, -186.22 USDT instead of -172.21). Reviewers rerun every strategy, so each PR gets one commit with the 1.0.1 result.json and README figures.

- sireadell-round-number-bid-101 = PR #387's branch + 1 commit (d5b2379)
- sireadell-quiet-market-grid-101 = PR #388's branch + 1 commit (3ee07b8)

To update the PRs: fast-forward each PR branch on the fork to its -101 branch:
`git push fork sireadell-round-number-bid-101:sireadell-round-number-bid` and `git push fork sireadell-quiet-market-grid-101:sireadell-quiet-market-grid` (plain push, no force; both are fast-forwards). Then delete the two -101 branches.

## 2. OKX sandbox entry

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sandbox-okx (from main 9a6856b): `examples/configs/sandbox-okx-ema-cross.json` (public BTC-USDT spot data, sandbox venue, the example EMA cross strategy, 5/13 on computed 1-minute bars, 0.01 BTC) and a "Paper trading" paragraph in docs/integrations/okx.md. `ShippedExampleTests` loads the new config (Bytex.Cli.Tests filtered run: 18 passed).

Why OKX: it has the fewest sandbox PRs (7 at Dec 22), and most of them are the bare config with no run log.

### Run it live (on the PC; exchanges are blocked in the cloud session)

```sh
git clone https://github.com/Sireadell/bytex bytex-okx && cd bytex-okx
git checkout sireadell-sandbox-okx
dotnet build -c Release
dotnet run -c Release --project src/Bytex.Cli -- --plugins examples/Bytex.Examples/bin/Release/net10.0 run --config examples/configs/sandbox-okx-ema-cross.json 2>&1 | tee sandbox-okx-run.log
```

Let it run until the log shows at least two filled orders (EMA 5/13 on 1-minute bars usually crosses within 30-60 minutes; warm-up is 13 bars), then press Ctrl+C once and let it stop cleanly. If `--plugins` with that path does not load the strategy, find the folder that holds Bytex.Examples.dll after the build and use it.

Before opening the PR, check the log shows: connection to OKX, instruments loaded, bars arriving, at least one order filled by the sandbox venue, and the clean stop (orders cancelled, disconnect). Strip any local paths or user names from the log. Do NOT commit the log file.

### PR

Title: `feat(configs): add an OKX BTC-USDT spot sandbox configuration with a live run`

Body:

```
## What and why

Adds `examples/configs/sandbox-okx-ema-cross.json`: a sandbox node on public OKX BTC-USDT spot data, the same node as the Binance and KuCoin sandbox examples, so OKX can be paper traded with `bytex run --config` and no key. `docs/integrations/okx.md` gets a short "Paper trading" paragraph pointing to it.

The OKX data client opens both public sockets at connect (`/ws/v5/public` for quotes and trades, `/ws/v5/business` for candles, see the Hosts section), so this config needs nothing beyond `instrumentType: spot`. The strategy reads computed one-minute bars built from the trade stream, and the sandbox venue fills against the quotes and trades the same client streams.

## Live run

Ran on <DATE> from <START> to <END> UTC on Engine 1.0.1 (main 9a6856b): <N> bars, <N> orders, <N> fills, clean stop.

<details><summary>Log of the run</summary>

```text
<PASTE THE LOG, TRIMMED TO THE START, EACH ORDER AND FILL, AND THE STOP>
```

</details>

## Tests

`ShippedExampleTests` loads every config in `examples/configs`, so the new one is covered: `dotnet test tests/Bytex.Cli.Tests --filter "FullyQualifiedName~ShippedExample"` passes.

- [ ] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [x] Not applicable (documentation, comments, build scripts only), because: configuration and docs only; the shipped-example test loads the new config.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)
```

Open it with `gh pr create --repo BYTEX-TRADE/bytex --head Sireadell:sireadell-sandbox-okx`. Nothing else to claim: the sandbox starter issues were never posted by the maintainers.
