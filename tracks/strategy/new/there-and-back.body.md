## What and why

Adds `examples/community/sireadell-there-and-back/`: a compiled C# strategy that holds half in USDT and half in ten coins, and goes back to those shares only when that banks at least 1 % after costs. Binance spot, daily candles, no loan, no short.

**Result. From January 2024 to November 2026, run once after the rules were pushed: +1.9 % after costs with a 37.5 % maximum drawdown. The same basket bought once and left alone lost 9.7 % and fell 45.3 %. Bitcoin alone made +40.8 %. Seven of eight pass marks were met. The one on drawdown in random baskets was not (63 %, against 70 %).**

**The small gain hangs on one coin.** MATIC's market ended in September 2024. The main run keeps it at its last price. Followed into its successor POL the account ends at -1.3 %, and with MATIC worth nothing at -1.8 %. The untouched basket is still about ten points behind in both.

**The idea.** When prices travel and come back, the account comes back with more money, and the README proves how much, for any prices at all:

> account >= opening balance x average of `sqrt(price / first price)` x 1.01 ^ (number of rebalances), less the first purchase's cost

The floor in this line is exactly what ten liquidity pools without fees (constant product, as Uniswap version 2) would be worth. What the account earns above it is what such pools lose to the traders who keep their prices right, "loss versus rebalancing" in the paper by Milionis, Moallemi, Roughgarden and Zhang. This account does those trades itself. Real pools charge fees, so this says nothing about any real one.

It is not a floor in dollars. It falls when prices fall, and a steady fall loses money.

| January 2024 to November 2026 | Return | Maximum drawdown |
| --- | ---: | ---: |
| **There and back** | **+1.9 %** | **37.5 %** |
| Untouched | -9.7 % | 45.3 % |
| Every 30 days instead | +2.1 % | 37.8 % |
| Random days instead, median of 100 | +2.7 % | |
| Bitcoin, bought and held | +40.8 % | 53.0 % |
| 500 random baskets, median | -17.1 % | 48.7 % |
| The same baskets untouched, median | -22.2 % | 50.2 % |

- **The timing has no edge.** Random days did as well. What helps is going back to half dollars at all.
- **87 % of the random baskets lost money**, though 73 % ended higher than untouched.
- **In a boom it lags.** In 2021 it made +234 %, the untouched basket +651 %. From 2020 to November 2026 the two end close together (+577 and +567 %), with drawdowns of 50 and 78 %. That run contains the years the rule was designed on.

**Order of events.** 2020 to 2023 was used to design the rule. 2024 to November 2026 was run once after the rules, run files and marks were pushed: [commit 2528592](https://github.com/Sireadell/bytex/tree/25285927dba44725cb5b888bfb1a8df3f3bf2cf5/examples/community/sireadell-there-and-back). I had used prices of some of these coins in earlier entries, and had read #3385, which reports for its own basket that rebalancing earned less than holding.

### Reproduce

From the repository root, Engine 1.0.1 (`0cc833d`), .NET 10 SDK:

```sh
dotnet build examples/community/sireadell-there-and-back/strategy -c Release -o ./data/there-and-back/plugins/there-and-back
dotnet run --project examples/community/sireadell-there-and-back/tool -c Release -- binance --list examples/community/sireadell-there-and-back/evidence/ranking-2024-01-01.csv --top 40 --from 2023-12-31 --to 2026-11-30 --out ./data/there-and-back/binance --catalog ./data/there-and-back/catalog-2024
dotnet run --project src/Bytex.Cli -c Release -- --plugins ./data/there-and-back/plugins backtest --config examples/community/sireadell-there-and-back/backtest.json --output ./reports
dotnet run --project examples/community/sireadell-there-and-back/tool -c Release -- check --config examples/community/sireadell-there-and-back/backtest.json --result reports/sireadell-there-and-back/result.json --catalog ./data/there-and-back/catalog-2024
```

Figures in `result.json`: 155 fills, `totalPnl` 1,907.99846666 USDT on 100,000 (final value 101,908.00), `maxDrawdownPercent` 37.50. `endingBalance` counts only the dollars, not the coins. The data is 1,323 small monthly files, each checked against Binance's published SHA-256. If `data.binance.vision` cannot be reached, add `--base https://s3-ap-northeast-1.amazonaws.com/data.binance.vision`, Binance's own storage behind it.

`check` works the run out again without the strategy's code or the Engine's accounts: the same 155 fills, and the same account on all 1,066 days. It also compares the floor with the ten pools on every day. The submitted run gives the same `result.json` on `main` at `3019939` (1.0.3), run times aside. The random baskets, marks, controls and an offline sample are in the README. In a fresh clone all its commands together took under three minutes and gave the same figures (with `--base`; I could not reach the official address from that machine).

## Tests

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

`dotnet test examples/community/sireadell-there-and-back/tests -c Release`: 47 of 47 pass. They cover the example of the README by hand, the proof on extreme prices, the pools, runs through `BacktestEngine`, markets that end, orders cut for volume, and restarts. The 57 shipped-example tests of `Bytex.Cli.Tests` pass with the folder in place. The second box is open because I did not run the full repository suite: this PR changes nothing outside its folder.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

The last two do not apply: no engine code and no dependencies change. The strategy is in `decimal`, roots included. In the tool `double` appears in statistics, in the made-up data, and as the first guess of a root that is then refined in decimal.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
