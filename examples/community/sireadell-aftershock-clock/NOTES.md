# Aftershock clock

**Status: a design. It has not been validated, backtested or run. No result exists.** Format: `strategy.json`, version 2 document.

## The idea in plain words

After a big earthquake, smaller ones follow. How often they come falls with time in a known way: about 1 divided by the time since the main shock (Omori, 1894; Utsu, 1961). Researchers have reported the same pattern in markets after large moves (Lillo and Mantegna, 2003). The danger does not end at a fixed hour. It halves each time the wait doubles.

So the strategy does not wait a fixed cooldown after a shock. It sells, then buys back in four equal parts at 3, 9, 27 and 81 hours. If the rate is K/t, the number of aftershocks expected between t and 3t is K x ln 3, whatever t is. **The three waits between the four parts therefore carry the same expected number of aftershocks**, over and above the ordinary background rate. That is why the steps triple. A new shock sells everything and restarts the clock.

It makes no forecast of direction. It only decides how fast to take risk back.

## Market and timeframe

`BTCUSDT` spot, long only, cash account, no leverage, 1 hour candles. The same document on `ETHUSDT` is the second market.

## Exact rules

| Part | Rule |
| --- | --- |
| Normal noise | ATR over 168 hours (one week), Wilder's smoothing, current candle included |
| Shock | candle high minus low is at least 5 x that ATR. Up and down moves both count |
| On a shock | sell the whole position at that candle's close, using a limit 1 % through the close |
| Clock | hours since the last shock **and** since the last exit of any kind. Both must have passed the step |
| Entry | at 3, 9, 27 and 81 hours: buy 20, 25, 33.3 and 50 % of the cash then free, with a limit 0.5 % through the close |
| Size | each part is about 20 % of the account at the time the ladder began, so the most held is about 80 % |
| Parts 2 to 4 | only while a position is open, so a missed first part does not start the ladder in the middle |
| Stop | resting sell stop 15 % below the average entry, moved when a part is added. The largest planned loss of one full ladder is about 12 % of the account, before gaps and fees |
| Target | none |
| Start | flat until the first shock in the data |

## Fills: read this before running

The Engine fills a plain market order sent at a candle close halfway from the close to that candle's high or low. On a shock candle, which is very wide by definition, that assumption alone could dominate the result. The document therefore sends limits through the close, which should fill at the close as taker with the normal fee. A **stress run is required and must be reported beside the main one**: change `orderType` to `market` on all five orders. If the conclusion changes, say so in the first paragraph of the README.

The sell is reduce-only, and the simulated venue asks for no free balance for reduce-only orders, so it can sit beside the resting stop. A real spot venue may refuse it until the stop is cancelled, so this document is for backtests as written.

At 100,000 USDT on this market that should be rare; count it.

## Data

Binance public archive, `data.binance.vision`, monthly 1 hour klines, January 2018 to November 2026, with the published SHA-256 files. Free, no account. The importer in our drawdown floor entry already reads this format.

The Engine's sample catalog **cannot show this strategy**: its candles have an almost constant range, so a 5 x ATR candle does not occur and nothing trades. The submitted run must use real data, with the download command and checksums.

## What would prove it wrong

1. Shocks do not cluster: the rate after a shock is no higher than on an average hour.
2. They cluster but do not fade like 1/t, so the tripling steps have no reason behind them.
3. The timing is worth nothing: evenly spaced steps with the same total waiting time do as well.

## Pass marks, fixed before any data was looked at for this rule

Controls: (A) even steps at 12, 24, 36, 48 hours. They add up to 120 hours, as 3 + 9 + 27 + 81 does, so an undisturbed ladder has the same exposure in total. Use `parameterOverrides`. (B) a constant holding equal to the strategy's average exposure (the constant mix rule in our drawdown floor code).

1. **Clustering**: shocks per hour in the 3 to 9 hour window after a shock are at least 3 times the average rate, on BTC and on ETH.
2. **Shape**: counts of next shocks in the 3 to 9, 9 to 27 and 27 to 81 hour windows are each between half and twice their mean. Count every later shock, not only the first, and first take away what the average hourly rate would give in a window of that length (6, 18 and 54 hours). The law is about the excess: the plain background grows with the length of the window.
3. **Value**: maximum drawdown is at least 15 % smaller (relative) than control B, on both coins.
4. **Timing**: return divided by maximum drawdown is above control A, on both coins.
5. **Cost**: total fees, average exposure, number of shocks and the market-order stress run are reported whatever they are.

If mark 1 fails, the idea is wrong. If 3 or 4 fails, the entry says that the law holds but does not pay.

Robustness, reported and not used to choose: shock size 4, 5, 6; step ratio 2, 3, 4.

Honesty note: BTCUSDT 1 hour candles for these years were already used in our drawdown floor entry, so BTC is not an unseen market to us. This rule was never run on it. ETH is the cleaner test.

## Main risks

- Selling after a sharp fall and buying back higher. This is the likeliest way to lose.
- Fees: a full cycle trades about 80 % of the account twice, about 0.16 % of the account at 0.1 % a fill.
- After the shock has happened, the first loss is already taken. Only the following ones can be avoided.

## Nearest entries

| Entry | What it does | How this differs |
| --- | --- | --- |
| #3604 post-shock volatility decay reclaim | shock arms a latch, waits until ATR is low, buys one EMA reclaim with a 2R target | no signal, no volatility threshold for coming back; four parts on a clock whose spacing comes from the decay law, and a new shock restarts it |
| #474 ATR flush snapback | buys the first bounce after a large fall | sells on the shock and does not trade the bounce |
| #3765 path-guarded compression bracket | places stops outside recent shocks | uses shocks to time exposure, not to place a bracket |
| #388 quiet-market grid (ours) | grid in quiet markets | no grid |

Checked against 1,026 downloaded pull requests: no match for "aftershock", "Omori" or "Hawkes".

## References (check before publishing)

- F. Omori (1894), "On the after-shocks of earthquakes".
- T. Utsu (1961), "A statistical study on the occurrence of aftershocks".
- F. Lillo and R. Mantegna (2003), "Power-law relaxation in a complex system: Omori law after a financial market crash", Physical Review E 68.
