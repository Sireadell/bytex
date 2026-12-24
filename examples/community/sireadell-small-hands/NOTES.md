# Small hands

Status: untested idea. The document parses as JSON and its wires all lead to real nodes, but it has not been through the engine's validator and no backtest exists.

## The idea in plain words

Bitcoin drops hard in one hour. Who sold?

Divide the coins traded in that hour by the number of trades. That gives the average trade size. If it is unusually small, the fall was made of many little sells, which may be nervous small holders. If it is unusually large, someone big wanted out and may not be done.

The strategy buys the first kind of fall and leaves the second alone.

## Rules (1h candles, BTCUSDT spot, long only)

| Part | Rule |
|---|---|
| Fall | this hour's percent change is at least 2 standard deviations below its 168-hour average |
| Who sold | this hour's average trade size is at least 1 standard deviation below its 168-hour average |
| Entry | both true, flat, 6 bars since the last position closed: market buy at the bar close |
| Stop | lowest low of the last 12 bars, this one included, less 0.5 ATR(14) |
| Target | 1.5 times the starting risk |
| Time stop | 24 bars |
| Size | 1% of balance at risk to the stop, never more than 50% of balance |

## Data, and the one unusual step

Free, no account: `https://data.binance.vision/data/spot/monthly/klines/BTCUSDT/1h/BTCUSDT-1h-YYYY-MM.zip`, each with a `.CHECKSUM` file. January 2020 to December 2025.

Every candle in those files also has a number-of-trades column (the ninth). The engine's candle has no place for it. So the import step writes a second candle series, `BINANCE/BTCUSDT-TRADES`, with the same times and prices and the trade count in the volume field. The strategy only reads it. It never sends an order there.

Two things to get right:

- In `backtest.json`, list `BTCUSDT-TRADES` before `BTCUSDT` under `data`. The two series share the same times. From reading the engine source, ties are fed in list order, so the count arrives before the price bar that triggers the decision. The other way round, trade size would be computed from last hour's count.
- The second market needs its own instrument definition in the catalog. The name `BTCUSDT-TRADES` is made up for this purpose and has not been tried.

First check before any run: export one hour, divide by hand, and compare with the node's value.

## Controls (settings only, same document)

| Arm | `ticketLo` | `ticketHi` | Meaning |
|---|---|---|---|
| Base | -20 | -1 | small trades |
| Opposite | 1 | 20 | large trades |
| No filter | -20 | 20 | any fall of that size |

## Pass marks, fixed now

1. At least 40 closed trades in the base arm and 40 in the opposite arm. Fewer means "cannot tell".
2. Base arm: average trade after 0.1% fees per fill, in units of its own starting risk, above zero.
3. Base arm beats both other arms on that measure.
4. Marks 2 and 3 hold in 2020 to 2022 and in 2023 to 2025 separately.
5. Largest fall in equity under 15%.
6. The sign of mark 3 is the same on ETHUSDT with no setting changed.

All six are needed. The settings above are guesses made before looking at data, and are not to be tuned afterwards.

## What would prove it wrong

If the opposite arm does as well or better, average trade size says nothing about who is selling and the idea is dead.

## Known weak points

- Large sellers split orders into small pieces. Small average size can hide a big seller, which would turn the idea upside down. The opposite arm tests exactly that.
- An average is crude. A few huge trades can hide thousands of tiny ones.
- Trade size drifts over the years and with the time of day. The 168-hour comparison covers one full week and handles the slow drift only.
- Buying sharp falls loses badly when the fall continues. The stop limits the size of each loss, not how many come in a row, and price can jump past a stop.

## Nearest rival entries

| Entry | What it does | How this differs |
|---|---|---|
| #3869 | how far price moved per unit of volume | uses price and volume only. Two hours with equal volume and equal fall look the same to it, however many trades made them |
| #1552 | volume absorption compared by time of day | total volume, not trade size |
| #2366 | buy and sell pressure from individual trades | asks which side was pushing. This asks how big the average trade was |
| #615 | buys after a run of red candles | no view on who sold |

A text search of the 547 saved strategy entries found none that uses the number of trades per candle or the average trade size. The saved copy can be out of date.
