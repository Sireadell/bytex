# 2 more ByteX bugs ready to post (round 66, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 26). Both are in the engine core and need no exchange keys.

- max-position-contract-multiplier: MEDIUM. The per-instrument position cap counts contracts, not base units, so on a contract worth 10 units an order 5x the cap gets through, and on a 0.01-unit contract a small order is refused.
- unrealized-newer-trade: LOW. With no quotes, unrealized P&L uses the last bar close even when a newer trade has printed. Same function as #3692's PR; the two branches merge cleanly.

---

## max-position-contract-multiplier

Branch: https://github.com/Sireadell/bytex/tree/sireadell-max-position-contract-multiplier

### Issue

TITLE: OrderPolicy compares MaxPositionBase (base units) with a contract count, ignoring the contract multiplier

`RiskLimits.MaxPositionBase` is documented as "the largest position a node may hold, in base-asset units" (`src/Bytex.Core/Engines/OrderPolicy.cs:246`), and the denial names the base currency ("cap of 1 BTC"). `OrderPolicy.TrimToMaxPosition` (`OrderPolicy.cs:1476`) compares that cap with the position (`Holding`, line 1488) and with `order.Quantity` (line 1501), both in contracts. It never applies `Instrument.Multiplier`, which the engine itself uses as base units per contract (`Instrument.NotionalValue`, `Instrument.cs:233`: `quantity * Multiplier * price`).

On a linear perpetual whose contract is 0.01 BTC (OKX-style `ctVal`), cap 1 BTC:
- Buy 50 contracts = 50 x 0.01 = 0.5 BTC. Expected: sent. Actual: denied, "order 50 would exceed the cap of 1 BTC".

On a contract of 10 base units each (Gate-style `quanto_multiplier`), cap 100 units:
- Buy 50 contracts = 500 units. Expected: denied. Actual: sent, so the position can be 5x the cap.

So the cap is 100x too tight in the first case and lets a 10x-too-large position through in the second.

Test: `OrderPolicyLimitsTests.Max_position_counts_contracts_in_base_units` in `tests/Bytex.Core.Tests/Engines/OrderPolicyLimitsTests.cs`. On main 1aa9c57:

```text
  Failed Bytex.Core.Tests.Engines.OrderPolicyLimitsTests.Max_position_counts_contracts_in_base_units(multiplier: "10", cap: "100", contracts: "50", allowed: False)
  Error Message:
   Assert.Equal() Failure: Collections differ
           ↓ (pos 0)
Expected: ["MAX_POSITION"]
Actual:   []
  Failed Bytex.Core.Tests.Engines.OrderPolicyLimitsTests.Max_position_counts_contracts_in_base_units(multiplier: "0.01", cap: "1", contracts: "50", allowed: True)
  Error Message:
   Assert.Equal() Failure: Collections differ
Expected: []
Actual:   ["MAX_POSITION: order 50 would exceed the cap of 1 B"···]
           ↑ (pos 0)
```

Related but different: #3554 (the spot reducing-close trim mixes coins and contracts in `TrimReducingQuantity`), #3026 (quote-quantity orders skip MaxPositionBase), #2769 (reversals). Inverse contracts are not touched here: their face is in the quote currency, so base units would need a price.

### PR

## What and why

`TrimToMaxPosition` compared `RiskLimits.MaxPositionBase`, which is documented and reported in base-asset units, with the position and the order in contracts. A linear contract carries `Multiplier` base units each, so a 0.01 BTC contract was capped 100x too tight and a 10-unit contract let a position 10x the cap through. The check now converts the held position and the order to base units (`contracts * Multiplier`) for linear derivatives before comparing. Spot holdings already come in coins and inverse contracts are left as they were.

Closes #ISSUE

## Tests

`OrderPolicyLimitsTests.Max_position_counts_contracts_in_base_units` covers multipliers 0.01 and 10, inside and past the cap. Two of its four cases fail without the fix.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## unrealized-newer-trade

Branch: https://github.com/Sireadell/bytex/tree/sireadell-unrealized-newer-trade

### Issue

TITLE: Cache.Price serves an old bar close over a newer trade, so Portfolio marks a position at the stale close

**What happens**

With no quote cached, `Cache.Price(id, Bid|Ask|Mid|Mark)` returns the newest bar close even when a trade arrived after that bar (`src/Bytex.Core/Caching/Cache.cs:682-690` on 1aa9c57). The last trade is read only when no bar is cached at all. `Price(id, Last)` itself prefers the trade, so the two disagree.

`Portfolio.UnrealizedPnl` asks for `Bid` (long) or `Ask` (short), then `Last`, then `Mark` (`src/Bytex.Core/Portfolios/Portfolio.cs:241-244`). Because `Bid` already comes back as the bar close, the `Last` step is never reached. A strategy that subscribes to bars and trades (or to hourly/daily bars beside a trade feed) gets unrealized P&L, total P&L and the backtest mark priced at the last bar close, up to a full bar old. `BacktestResult.Mark` uses the same chain.

**Example (hand-worked)**

Long 2 BTC at 50,000. A 1-minute bar closes at 50,000 at 00:01:00; a trade prints at 50,500 at 00:01:30. No quote.
Expected: no bid, so mark at the last trade: 2 x (50,500 - 50,000) = 1,000 USDT (the existing test `Unrealized_pnl_falls_back_to_the_last_trade_without_quotes` states this rule).
Actual: marked at the 00:01:00 close: 0 USDT.

**Test**

`PortfolioTests.Unrealized_pnl_without_quotes_uses_a_trade_newer_than_the_last_bar` in `tests/Bytex.Core.Tests/Portfolios/PortfolioTests.cs`. It also checks `Price(Last)` is 50,500. Output on 1aa9c57:

```text
  Failed Bytex.Core.Tests.Portfolios.PortfolioTests.Unrealized_pnl_without_quotes_uses_a_trade_newer_than_the_last_bar [62 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 1000.00000000 USDT
Actual:   0.00000000 USDT
```

Related but different: #358 (picks the newest bar across series; fixed), #3692 (order book ignored), #841 (simulated venue's own latest price), #4559 (LastPrice stop on non-trade candles).

### PR

## What and why

With no quote, `Cache.Price` for bid, ask, mid or mark returned the newest bar close even when a trade arrived after that bar, so `Portfolio.UnrealizedPnl` (and `BacktestResult.Mark`) valued a position at a close up to a bar old and never reached its own fallback to the last trade. The fallback now takes the last trade when it arrived after the newest bar (compared by `CreatedTime`, the time each reached the cache), and the bar close otherwise. Bar-only and trade-only caches behave as before; `Last` is unchanged.

Closes #ISSUE

## Tests

`PortfolioTests.Unrealized_pnl_without_quotes_uses_a_trade_newer_than_the_last_bar`: a long of 2 at 50,000, a bar closing at 50,000 and a later trade at 50,500 must mark at 1,000 USDT. It fails without the fix (0 USDT). Bytex.Core.Tests (2062), Bytex.Backtest.Tests (1003) and Bytex.Documents.Tests (635) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
