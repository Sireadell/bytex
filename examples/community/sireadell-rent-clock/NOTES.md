# Rent clock

Untested design. The document has not been through the Engine's validator. No figure below is a result.

## The idea in plain words

Most strategies close a slow trade in one of two ways: after a fixed number of candles, whatever it is doing, or never.
Here a trade pays rent for the time it uses. The first two days are free. After that it owes profit that grows with the
clock: one R per week, where R is the distance from the entry to its stop. A trade that keeps up may stay. A trade that
falls behind is closed at that hour, even if it is still in profit.

It is a time exit that knows how the trade is doing. A flat trade is out after about two days. A trade that made 1R
quickly and then stopped is out after about nine days. A strong one can stay the full four weeks.

The entry is kept plain on purpose: one fixed moment a week and one trend check. The exit is what is being tested, and
the controls below share the same entry.

## Rules

- Market: BTCUSDT spot, long only, cash account, no leverage. Candles: 1 hour.
- **Entry**: at the hourly close stamped Monday 00:00 UTC, buy if the close is above its 672-hour (28-day) average and
  nothing is held. At most one entry a week. A week that starts while a trade is open is skipped.
- **Stop**: 8 x ATR(168) of the hourly candles below the fill, resting at the venue, never moved. That distance is 1 R.
- **Rent**: `owed = (hours held - 48) / 168`, in R. From hour 48 on, close at the first hourly close where open profit in R
  is below `owed`. Examples: at 48 hours it owes 0 R, at 216 hours 1 R, at 384 hours 2 R.
- **Longest hold**: 672 hours.
- **Size**: 0.5 % of the free balance at risk between the signal close and the stop, never more than 50 % of the balance.
- One position at a time. No target, no trailing stop.

Two details to state in a README. The size uses the signal close, while the real stop is set from the fill. And rent is
judged on hourly closes, so a dip inside an hour does not end the trade.

## Data

Binance public archive, no account: `data.binance.vision`, spot monthly 1h klines, BTCUSDT, 2018-01 to 2026-11, checked
against the published SHA-256. **Candles must be stamped at the end of the hour.** Binance files carry the open time; with
an unshifted import the entry would fall one hour later. Settings are judged on 2018 to 2021; 2022 to 2026-11 is run once.

## Controls, same entry, size and stop

| Name | Overrides | Question |
| --- | --- | --- |
| No rent | `freeBars` 100000 | Does any early exit help? |
| Breakeven check | `barsPerR` 1000000 | Is rising rent better than asking only for "not losing" after two days? |
| Fixed clock | `freeBars` 100000, `maxBars` = average holding time of the rent run on 2018 to 2021, rounded to a day | Is rent better than a plain time stop of the same average length? |
| Other days | `days` set to each of the other six weekdays | Does the answer depend on Monday? |

The fixed clock is the control that matters. Without it, any gain could simply come from holding for less time.
The other-day runs change only the `days` text on the `monday` node. Use one copy of the document per day, or turn `days` into a document parameter of type string.

## Pass marks, fixed now

All on 2022-01 to 2026-11, after 0.1 % per fill and the Engine's own market-order fill.

1. Average result per trade, in R, is higher than the fixed clock control by at least 0.05 R.
2. Net profit per hour in the market is higher than in the no-rent control.
3. Maximum drawdown is no larger than in the no-rent control.
4. The sign of mark 1 is the same for at least 5 of the 7 entry weekdays.
5. At least 80 closed trades; with fewer, the result is reported as undecided.

The main outcome is the difference between exits. Whether the strategy makes money is reported and is not promised.

## What would prove it wrong

- The fixed clock does as well: progress adds nothing beyond elapsed time.
- It cuts trades that later run. Trend profits often come from a few late winners, and rent evicts slow starters. This is
  the most likely way to fail. The README should list the largest winners of the no-rent run and what rent did to them.
- Extra trades use up the gain in fees and fill cost: the Engine fills a market order sent at a close halfway to that
  candle's high or low.

## Nearest rival entries and how this differs

- **#34, #35** (seois011011-hue) and many others: a fixed time stop of N candles, often called an exit for stalled trades. It
  does not look at progress. Ours has a required profit that rises with time.
- **#3909** (astrorehan, recovery relay): adds up time spent below a peak and exits when that budget is used. It charges for
  decline from a peak. Ours charges for time from the entry, so a trade that never falls can still be closed.
- **#3330** (yipchiuwong, weekend box): also a Monday decision, but a resting breakout order with a 48-hour stop.

No entry text we searched describes a profit requirement that grows with holding time. The text was cut at about 7,500
characters per entry and 258 entries mention some time stop, so this check is good but not complete.
