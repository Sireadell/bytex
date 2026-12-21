# 2 more ByteX bugs ready to post (round 20, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 21).

---

## paper-funding-per-update

Branch: https://github.com/Sireadell/bytex/tree/sireadell-paper-funding-per-update

### Issue

TITLE: Paper venue charges a full funding payment for every streamed funding rate (every second on Binance), not once per funding time

A sandbox (Paper) venue on a perpetual subscribes to `data.funding.{venue}.*` and passes every `FundingRateUpdate` to `SimulatedExchange.ProcessFundingRate`, which charges `size x price x rate` each time (src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:258 and :596 on 1aa9c57).

Live data clients do not publish settlements. They republish the rate for the coming funding time on every mark-price message. docs/integrations/binance.md says funding comes from `markPrice@1s`, and docs/integrations/kucoin.md calls it the *predicted* rate. So a Paper position on Binance pays the 8-hour funding once per second, about 28,800 times per period. A 1 BTC long at 100,000 USDT with a 0.01% rate pays 10 USDT per second, so the account is drained within hours.

Expected: one payment per funding time (`NextFundingTime`), at the rate quoted for that time. Actual: one payment per message.

Test: `Funding_is_charged_once_per_funding_time_not_for_every_streamed_prediction` in tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs. A long position of 1 contract, bid 99, nine updates one second apart, all for the same funding time 10 s ahead at 1%. Before that time passes, no payment is due. After an update for the next funding time arrives, exactly one payment of 99 x 1% = 0.99 USDT should exist.

```text
Assert.Empty() Failure: Collection was not empty
Collection: [FundingPayment { MarketKey = bx-market:v2/BINANCE/BTCUSDT-PERP, Rate = 0.01, SignedQuantity = 1, Price = 99.00, Amount = -0.99000000 USDT, EventTime = 2023-11-14T22:13:21.0000000Z }, FundingPayment { ... Amount = -0.99000000 USDT ... }, ...]
```

Nine payments (8.91 USDT) had been charged before the funding time arrived.

### PR

## What and why

A Paper venue charged a full funding payment for every `FundingRateUpdate` it received. Live clients republish the rate for the coming funding time on every mark-price message (Binance `markPrice@1s`), so a Paper position paid funding once per second instead of once per funding time.

The sandbox now holds the latest rate quoted for each market's `NextFundingTime`. It charges that rate once, when an update for a later funding time shows that the earlier one has passed. An update with an older funding time is ignored. An update without a funding time is still charged as it arrives, as before. The change is private to `SandboxExecutionClient`, and backtests are unchanged.

Closes #ISSUE

## Tests

`Funding_is_charged_once_per_funding_time_not_for_every_streamed_prediction` (tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs) fails without the fix: nine payments are charged before the funding time. With the fix it gets exactly one payment of 0.99 USDT. The existing `Funding_is_applied_once_per_published_update_only_while_connected` (no funding time) still passes.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bitget-outage-candle-close

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-outage-candle-close

### Issue

TITLE: BitgetDataClient publishes a partial candle and flat bars as final while the socket is down

## What happens

`BitgetDataClient.CloseCandlesLoopAsync` (`src/Bytex.Adapters.Bitget/BitgetDataClient.cs:815-845` at `1aa9c57`) closes a candle by the clock 2 s after its interval ends and seeds a flat zero-volume candle for the next interval. It keeps doing this while the public socket is disconnected (`OnDisconnected`, line 120, only reports the drop). So during an outage the strategy gets the candle in hand as a final bar with only its pre-outage trades, then one flat bar per interval of the outage. When the socket returns, the resubscription snapshot carries the venue's real row for that candle, but `_forming` already holds the synthesized newer candle, so the real row is never published.

Hyperliquid's client got the opposite rule in 1.0.1 (`HyperliquidDataClient.cs:130-139`, `:571`): "A missing trade during an outage can change every field of a forming candle. Neither the clock nor a successor can confirm its pre-disconnect snapshot." Bitget's twin loop has no such guard.

## Expected vs actual

1-minute spot bars. Candle 17:53 in hand (close 83720.0, volume 1); the socket drops and reconnects; the clock passes 17:54:05; the resubscription snapshot carries the 17:53 row with close 83725.0, volume 3.

- Expected: the 17:53 bar is published from the venue's row: close 83725.0, volume 3.
- Actual: the clock publishes the pre-outage state (close 83720.0, volume 1) and the snapshot row is ignored.

## Test

`BitgetDataClientTests.A_candle_held_across_a_dropped_socket_is_not_closed_by_the_clock` in `tests/Bytex.Adapters.Tests/Bitget/BitgetDataClientTests.cs` (a second series closed by the same clock tick proves the tick ran, so the test does not depend on timing):

```text
  Failed Bytex.Adapters.Tests.Bitget.BitgetDataClientTests.A_candle_held_across_a_dropped_socket_is_not_closed_by_the_clock [2 s]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 83725.0
Actual:   83720.00
```

### PR

## What and why

`BitgetDataClient`'s closing loop kept closing candles by the clock while the public socket was down. The candle in hand was published as final with only its pre-outage trades, then flat zero-volume bars followed for each interval of the outage, and the venue's real row in the resubscription snapshot was ignored.

A candle held across a disconnect is now marked unconfirmed: the clock skips it, and only the venue's own row for that open (from the resubscription snapshot or an update) replaces or closes it. If the venue sends no row for it, it is dropped rather than published. This matches the rule Hyperliquid's client got in 1.0.1. No public API change.

Closes #ISSUE

## Tests

`BitgetDataClientTests.A_candle_held_across_a_dropped_socket_is_not_closed_by_the_clock` fails without the fix (published close 83720.00 instead of the venue's 83725.0) and passes with it. It waits for a second series closed by the same clock tick, so it does not depend on timing.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

🤖 Generated with [Claude Code](https://claude.com/claude-code)

