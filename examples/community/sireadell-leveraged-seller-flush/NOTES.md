# Who is selling: leveraged seller flush

## Idea in plain words

A sharp fall can come from two kinds of seller. Owners sell coins they hold, usually on the ordinary (spot) market. Traders using borrowed money are closed out by the exchange on the perpetual futures market, whatever the price. The second kind has no choice, so the perpetual is pushed below spot for a while.

The strategy buys spot BTC after a sharp fall only when the perpetual is at an unusually deep discount to spot. The claim is that a fall caused by forced sellers bounces more often than the same fall caused by owners. The perpetual is only read. It is never traded.

## Rules

Market traded: BTCUSDT spot. Market read: BTCUSDT perpetual. Timeframe: 1 hour.

1. Fall: the 6-hour spot return is at least 2 standard deviations below its own 720-hour average (`fallZ` -2).
2. Discount: the gap (perpetual close / spot close - 1, in percent) is at least 2.5 standard deviations below its own 720-hour average (`discZ` -2.5).
3. Both must become true together at an hourly close. The strategy must be flat.
4. Entry: a buy limit at that hour's spot close, cancelled one bar later if unfilled. A plain market order is not used because, with candle data, the engine prices it halfway from the close to the bar's high. After a crash bar that is far above the close.
5. Stop: 3 ATR (24 hours) below the fill, placed at the venue.
6. Exit: 24 hourly bars after entry, at market. There is no profit target and no trail.

Size: a stop-out should cost 0.5% of the balance, and no entry may use more than 50% of free balance. No borrowing is needed and there are no shorts.
Brakes: 24 bars of rest after any closed trade, and no new entry on a UTC day that has lost 1.5%.

## Data

Free, no account: Binance public archive (data.binance.vision), hourly candles for `spot` BTCUSDT and `futures/um` BTCUSDT. Suggested period: February 2020 through November 2026. Check the first futures month and every checksum. Keep a list of missing hours in either series.

In `backtest.json` the perpetual series is listed BEFORE spot on purpose. The engine plays bars with the same timestamp in the order they were added. Listed the other way round, the discount would be one hour old.

## The controls

- `control.json`: the same fall, but the discount is NOT unusual. This is the test that matters.
- `strategy.json` with `discZ` at -1 as a weak filter, to see whether the effect grows with the discount.
- The strategy with a market entry in place of the limit, to show the worst-case price.

## Pass marks, fixed before looking at any data

Costs: 0.1% per fill.

1. At least 40 closed trades. With fewer, the verdict is "not enough evidence", whatever the profit.
2. Average net result per trade is above zero.
3. Average net result per trade beats `control.json` by at least 0.30 percentage points.
4. The strategy beats the control in both halves of the period (split at 30 June 2023).
5. Still above zero after removing the best 3 trades.
6. Maximum drawdown no more than 10%.
7. At least 6 of these 8 neighbours beat the matching control: `discZ` -2 or -3, `fallZ` -1.75 or -2.25, `holdBars` 12 or 48, `atrMult` 2 or 4, one change at a time.

All seven or it failed. Publish the failure too, and do not retune the numbers afterwards.

## What would prove it wrong

- Falls without the discount bounce just as well. Then the discount carries no information.
- The profit sits in one or two events, such as March 2020.
- The gain disappears with a market entry. Then the limit fill assumption is doing the work.

## Nearest entries

- #1638 (SOL funding squeeze) and #2701 (BTC and ETH funding gap): both use funding, which settles every few hours. This uses the price gap at the close of the falling bar.
- #2136 (spot and perpetual carry over 30 coins) and #3763 (quarterly premium pair): hedged trades that earn the gap. This takes no hedge and uses the gap only to judge who is selling.
- #474 and #2547 (single-market washout buying): they see that price fell, not which market pushed it.

## Known weak points

- Two hourly closes are not taken at exactly the same instant, so a small gap can be noise.
- The perpetual normally trades slightly below or above spot for weeks. That is why the gap is compared with its own recent history.
- The limit order may miss the best bounces and fill in the worst falls. The unfilled count must be reported.

## Not confirmed

- The venue is set to a margin account because the engine refuses a perpetual instrument on a cash account. That spot buying behaves properly on that account type must be checked.
- Whether the limit at the close fills at once or waits for the next bar in a candle-only run.

## Status

UNTESTED. Nothing here has been run or validated by the engine. No price data was looked at. Only the shape of the files was checked: they parse as JSON, and every node, port and connection used matches the node catalogue in the repository. Run `bytex` validation first.
