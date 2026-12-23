# 2 more ByteX bugs ready to post (round 27 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: derivative-account-leverage HIGH (same defect as #1945/#1948/#1950, on four other venues), worked-order-report-value LOW.

---

## derivative-account-leverage

Branch: https://github.com/Sireadell/bytex/tree/sireadell-derivative-account-leverage

### Issue

TITLE: Gate, Bitget, KuCoin and Kraken futures clients never tell the account the configured leverage, so it stays at 1x

In 1.0.1 the Binance, Bybit and OKX derivative clients started passing `defaultLeverage: _config.Leverage` to `GenerateAccountState` (after #1945, #1948, #1950). The other derivative clients that apply a configured `leverage` still publish account states with no leverage:

- `src/Bytex.Adapters.Gate/GateFuturesExecutionClient.cs:467` and `:510`
- `src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:556` (futures product types)
- `src/Bytex.Adapters.Kucoin/KucoinFuturesExecutionClient.cs:377` and `:432`
- `src/Bytex.Adapters.Kraken/KrakenFuturesExecutionClient.cs:499` and `:534`

Each of these sets the leverage at the venue on connect (or sends it on every order on KuCoin), but `MarginAccount.Leverage(...)` stays at its default of 1. With `leverage: 3`:

- `OrderPolicy` (`src/Bytex.Core/Engines/OrderPolicy.cs:773`) margins every opening order at 1x, so an order the venue would accept at 3x is denied `INSUFFICIENT_MARGIN`.
- A strategy document with `account.leverage: 3` faults in `DocumentStrategy.CheckLeverage` ("this venue grants 1x") and never trades.

Expected: `AccountState.DefaultLeverage` equals the configured leverage, as the Binance/Bybit/OKX tests already assert. Actual: null.

Tests (fail on 1aa9c57):
- `GateRecordedExecutionTests.Futures_account_states_include_the_configured_leverage`
- `BitgetExecutionClientTests.A_derivative_account_state_includes_the_configured_leverage`
- `KucoinFuturesExecutionClientTests.The_account_state_includes_the_configured_leverage`
- `KrakenExecutionClientTests.The_futures_account_state_includes_the_configured_leverage`

```text
Failed Bytex.Adapters.Tests.Gate.GateRecordedExecutionTests.Futures_account_states_include_the_configured_leverage
  Assert.Equal() Failure: Values differ
  Expected: 3
  Actual:   null
Failed Bytex.Adapters.Tests.Bitget.BitgetExecutionClientTests.A_derivative_account_state_includes_the_configured_leverage
  Expected: 3
  Actual:   null
Failed Bytex.Adapters.Tests.Kucoin.KucoinFuturesExecutionClientTests.The_account_state_includes_the_configured_leverage
  Expected: 5
  Actual:   null
Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.The_futures_account_state_includes_the_configured_leverage
  Expected: 5
  Actual:   null
```

### PR

## What and why

Closes #ISSUE

The Gate futures, Bitget futures, KuCoin futures and Kraken futures execution clients now pass the configured leverage as `defaultLeverage` on every account state they publish, as the Binance, Bybit and OKX clients have done since 1.0.1. Before this change the cached margin account on these venues stayed at 1x while the venue traded at the configured leverage. `OrderPolicy` then margined orders at 1x, and a document written for more than 1x faulted before it traded. Bitget passes it only for its futures product types, the way Binance does. A null leverage still means "unchanged".

## Tests

- `GateRecordedExecutionTests.Futures_account_states_include_the_configured_leverage` (REST snapshot and streamed balance)
- `BitgetExecutionClientTests.A_derivative_account_state_includes_the_configured_leverage`
- `KucoinFuturesExecutionClientTests.The_account_state_includes_the_configured_leverage`
- `KrakenExecutionClientTests.The_futures_account_state_includes_the_configured_leverage`

All four fail without the fix (`Expected: 3/5, Actual: null`).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## worked-order-report-value

Branch: https://github.com/Sireadell/bytex/tree/sireadell-worked-order-report-value

### Issue

TITLE: Backtest order report shows a TWAP order's estimate against an executed value of 0 after every piece filled

**What happens**

An `act.order` with `"work": { "algorithm": "twap" }` sends one parent order that `TwapSchedule` cuts into pieces. The parent never reaches the venue (`src/Bytex.Core/Trading/TwapSchedule.cs:28`), so its pieces carry the fills. The parent is the order the node sized, so only its row has `SizingReferencePrice` and `EstimatedQuoteNotional`. But `OrderReportRow.From` (`src/Bytex.Backtest/Results.cs:649-656`, called at `:353`) sums only the order's own `OrderFilled` events and commissions. The parent row therefore shows an estimate of about 5,000 USDT against `ExecutedQuoteNotional` 0 and `QuoteCommission` 0. The pieces show executed values with no estimate. For a worked order, the estimate-vs-executed comparison these 1.0.1 columns exist for can't be read from any row.

`docs/concepts/documents.md:199-215` says the node reports a worked order as one order, filled at what the pieces averaged. It also says executed notional is summed over actual fills.

**Expected vs actual** (WorkedOrderTests fixture: 5,000 USDT notional, TWAP 5 min / 1 min, 1 USDT fee per fill)

- Expected executed: the sum of LastQty × LastPx over the 5 fills (all of them the pieces') = 5002.99934960 USDT, which equals quantity × position AvgPxOpen. Expected commission: 5 × 1 = 5 USDT.
- Actual: 0.00000000 USDT executed, 0 commission.

Related but different: #2990 (emulated release drops the sizing reference), #2877/#3520 (quote-sized estimate), #2905 (rounding).

**Test**: `WorkedOrderTests.The_report_row_of_a_worked_order_counts_what_its_pieces_filled` in `tests/Bytex.Documents.Tests/WorkedOrderTests.cs`

```text
  Failed Bytex.Documents.Tests.WorkedOrderTests.The_report_row_of_a_worked_order_counts_what_its_pieces_filled [491 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 5002.99934960 USDT
Actual:   0.00000000 USDT
```

### PR

## What and why

A TWAP (worked) order never reaches the venue. Its spawned pieces carry the fills. The parent is the row that holds the sizing reference and the estimated quote notional, but `OrderReportRow.From` summed only the parent's own fills and commissions. It reported 0 executed and 0 quote commission after every piece had filled.

`BacktestResult` now passes the parent's spawned orders (`cache.OrdersForExecSpawn`) to `OrderReportRow.From`. That method is internal, so the public API does not change. The parent row sums the pieces' fills and quote commissions. Each piece's row is unchanged. One sentence in `docs/concepts/documents.md` says so.

Closes #ISSUE

## Tests

`WorkedOrderTests.The_report_row_of_a_worked_order_counts_what_its_pieces_filled` fails on 1aa9c57: it expects 5002.99934960 USDT and gets 0.00000000 USDT. It passes with the fix. It also checks that each piece's own executed value is unchanged. Bytex.Documents.Tests (636) and Bytex.Backtest.Tests (1003) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
