## What and why

Adds `examples/community/sireadell-paid-to-wait/`: a compiled C# strategy that holds bitcoin and ether while a 200-day trend is up. When it turns down the coins are not sold. One coin-margined quarterly future is sold for their whole dollar value, and the account is worth a fixed number of dollars, written on the ticket. 1 hour candles, Binance spot and coin-margined futures.

**Result. All six marks set beforehand are met. From January 2024 to November 2026 the account ended 5.7 % (BTC) and 11.4 % (ETH) above the same trend rule waiting in idle USDT.**

| BTC and ETH, January 2024 to November 2026, in dollars | Return | Maximum drawdown |
| --- | ---: | ---: |
| **Paid to wait** | **+57.4 %** | **30.4 %** |
| The same rule, waiting in idle USDT | +45.2 % | 31.8 % |
| Buy and hold | +7.0 % | 60.3 % |

**Why the dollars are fixed.** Sell `N` dollars of inverse contracts at `F0` against `N / F0` coins. At any price `F`, `coins + N(1/F - 1/F0) = N/F` coins, which are worth `N` dollars. So there is no liquidation price. The tests run this through the Engine with prices that go to 100 times and to a hundredth of themselves.

**Read this before the figures.**

- **The gain is about a deposit rate.** Had the waiting USDT earned 4 % a year, the lead would be about 1 % for BTC and 5 % for ETH over the whole period. In development it was close to nothing.
- **The trend rule is ordinary and brings the large drawdown.** Late trend signals, run as controls, were paid about as well or better: the premium pays whoever waits.
- **`result.json` counts in coins.** While the account stands still in dollars and bitcoin rises, it shows a fall (48 % for BTC, 54 % for ETH at the worst). The tool prints the dollar curve and shows that both agree.
- **One future came late.** Binance added the March 2027 futures to its archive after this run. With them the account ends at +56.3 % instead of +57.4 %, and all six marks are still met. Both runs are in the folder.
- **Few bets.** 8 of the 30 futures were held for 50 days or more and earned 5,297 dollars. The 20 shorter ones lost 282 together.

The centre of the README is a table of every future sold: dollars on the ticket, dollars delivered, the gap, and how much of it is fees, coins not covered, and premium left behind by leaving early. The four tickets held to the switch came in 0.05 % below the promise on average.

**Honest context.** 2020 to 2023 was used to design the rule. 2024 to November 2026 was run once after the rules were pushed: [frozen commit](https://github.com/Sireadell/bytex/tree/fbafa7fafff4a16ca83ac3aed29a3eab3ab20b00/examples/community/sireadell-paid-to-wait). Before that I had read the published summaries of #3763 and #3386, which say that premiums were small in 2025 and 2026, so I was not blind to their level. Selling a future against coins is a known practice. Later changes to the tool are in `CHANGES.md`. None touches the rule, the judged run or a mark.

### Reproduce

From the repository root, Engine 1.0.1 (`0cc833d`), .NET 10 SDK:

```sh
E=examples/community/sireadell-paid-to-wait
D=./data/paid-to-wait
dotnet build $E/strategy -c Release -o $D/plugins/paid-to-wait
dotnet run --project $E/tool -c Release -- binance --set main --out $D/binance --catalog $D/catalog
dotnet run --project src/Bytex.Cli -c Release -- --plugins $D/plugins backtest --config $E/backtest.json --output ./reports
dotnet run --project $E/tool -c Release -- check --catalog $D/catalog --result reports/sireadell-paid-to-wait/result.json
dotnet run --project $E/tool -c Release -- tickets --catalog $D/catalog --result reports/sireadell-paid-to-wait/result.json
```

Figures in `result.json`: 132 fills, no liquidation, a total profit of 0.15617392 BTC on 1 BTC and of 19.98379757 ETH on 18.53 ETH. The data is 388 monthly files checked against Binance's published SHA-256. `check` shares no code with the strategy and agrees with the Engine at all 25,560 hours of each coin. The controls and seven thinner coins are in the README, with their outputs in `evidence/results/`. `sample` makes offline data for a run without a network. The judged run gives the same `result.json` on `main` at `3019939` (1.0.3), run times aside.

## Tests

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

`dotnet test examples/community/sireadell-paid-to-wait/tests -c Release`: 48 of 48 pass. They cover the rule by hand, the fixed dollars at extreme prices, delivery, missing and thin futures, a trend that turns during a switch, restart, and the replay. The second box is open because I did not run the full repository suite: this PR changes nothing outside its folder.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

The last two do not apply: no engine code and no dependencies change. Prices, quantities and balances are `decimal`. `double` appears only in the generator of made-up offline data, in some tests, and where the tool takes logarithms to compare two finished runs.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
