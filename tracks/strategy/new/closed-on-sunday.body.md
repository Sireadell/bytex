## What and why

Adds `examples/community/sireadell-closed-on-sunday/`: a compiled C# strategy for somebody who changes a fixed amount of money every week anyway. At the weekend the currency market is shut, but Binance still trades EURUSDT, PAXGUSDT, USDTTRY and USDTBRL. If the price on Sunday evening is lower than on Friday evening, it buys then. If not, it waits for Monday 09:00 UTC. The amount never changes, there is no threshold and no fitted number.

**Result. January 2024 to November 2026, run once after the rules were pushed: 5.9 cents saved on each 100 dollars, against half the money on each day (t 4.4, 608 purchases on 152 separate weekends). All seven pass marks were met. In a second set of six other currencies it saved nothing (0.2 cents), and in 2026 almost nothing in the first set either (0.6).**

**It is not a way to make money.** It saves a little more than half of one 10 cent trading fee, and cannot be traded on its own. Against somebody who simply always buys on Monday the lead is 2.9 cents with a `t` of 1.5, which may be luck. Most of the gain is not buying at a dear Sunday.

**Why the fee does not matter.** With a fee `f`, `D` dollars buy `D / (1 + f) / price` on either day. Coins under the rule divided by coins under another schedule has the same `1 / (1 + f)` above and below, and it falls out. So an effect too small to trade can still be of use to somebody who buys anyway.

| Cents for each 100 dollars, against half and half | 2024 | 2025 | 2026 | All | t |
| --- | ---: | ---: | ---: | ---: | ---: |
| EURUSDT | 7.7 | 7.1 | 3.3 | 6.1 | 4.7 |
| PAXGUSDT | 13.4 | 12.7 | -17.0 | 3.5 | 0.8 |
| USDTTRY | 4.3 | 4.0 | 0.8 | 3.1 | 2.3 |
| USDTBRL | 8.5 | 9.4 | 15.4 | 11.0 | 4.9 |
| **The four with marks, each week once** | **8.5** | **8.3** | **0.6** | **5.9** | **4.4** |
| Second set, no mark: ZAR, MXN, COP, PLN, ARS, UAH | -1.0 | 0.3 | 1.5 | 0.2 | 0.2 |
| The same rule on other weekdays, best of six | | | | 2.0 | 1.3 |
| The same rule on 12 large coins, which have no closed home market | | | | -10.0 | -1.1 |

- **The markets were chosen after seeing 15.** The six with a large and free home market were kept, and four of them still trade. That is the main weakness, and the reason for the second set. Over all ten pairs the rule is no better than always buying on Monday.
- **The real is another story than the euro.** USDT was no cheaper in Brazil on Sunday evening than on Friday on 139 of 152 weekends, so most of that gain is the avoided Sunday.
- **A wider gap between bid and ask on Sunday would eat it.** Candles do not show that gap. With Sunday 10 cents dearer the rule is 0.5 cents behind always Monday.

**Order of events.** 2020 to 2023 was used to design the rule. 2024 to November 2026 was run once after the rules, code, run files and marks were pushed: [commit 296d491](https://github.com/Sireadell/bytex/tree/296d491fb2be0b6d215ee3fc365b574954b8b5af/examples/community/sireadell-closed-on-sunday). Known beforehand from the news: gold rose, the lira fell, and PAXG jumped on a weekend in April 2024. That weekend was the best of the 152. Without it the gain is 5.4 cents.

### Reproduce

From the repository root, Engine 1.0.3 (`3019939`), .NET 10 SDK:

```sh
dotnet build examples/community/sireadell-closed-on-sunday/strategy -c Release -o ./data/closed-on-sunday/plugins/closed-on-sunday
dotnet run --project examples/community/sireadell-closed-on-sunday/tool -c Release -- binance --out ./data/closed-on-sunday/binance --catalog ./data/closed-on-sunday/catalog
dotnet run --project src/Bytex.Cli -c Release -- --plugins ./data/closed-on-sunday/plugins backtest --config examples/community/sireadell-closed-on-sunday/backtest.json --output ./reports
dotnet run --project examples/community/sireadell-closed-on-sunday/tool -c Release -- check --config examples/community/sireadell-closed-on-sunday/backtest.json --catalog ./data/closed-on-sunday/catalog
```

Figures in `result.json`: 608 orders, `totalPnl` 1,835.17314993 USDT, 46,713.28 TRY and 486.15 BRL, `maxDrawdownPercent` 20.23 in USDT. They value what is held, which is the market's doing. The rule is judged by the price paid, which `check` prints for each market and year. The data is 336 small monthly files, each checked against Binance's published SHA-256. If `data.binance.vision` cannot be reached, add `--base https://s3-ap-northeast-1.amazonaws.com/data.binance.vision`, Binance's own storage behind it.

`check` works the run out again from the candles, without the strategy's code: the same 608 fills. It refuses any candle that had not ended when an order was sent. The marks, controls and an offline sample are in the README. In a fresh clone all commands of the README together took two and a half minutes and gave the same figures, and the same `result.json` apart from run times (with `--base`; I could not reach the official address from that machine).

## Tests

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

`dotnet test examples/community/sireadell-closed-on-sunday/tests -c Release`: 63 of 63 pass. They cover weeks worked out by hand, the two lines about the fee, both clock changes, a holiday, missing prices, maintenance on Sunday and on Monday, thin and ended markets, four markets in one account, restarts, and choices that peek at a later candle. The 49 shipped-example tests of `Bytex.Cli.Tests` pass with the folder in place. The second box is open because I did not run the full repository suite: this PR changes nothing outside its folder.

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

The last two do not apply: no engine code and no dependencies change. The strategy and the replay are in `decimal`. In the tool `double` appears in statistics and in the made-up data.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
