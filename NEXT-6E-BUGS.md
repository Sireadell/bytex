# 6 more ByteX bugs ready to post (round 15 drafts)

Each fix is on its own branch in your fork, cut from BYTEX-TRADE/bytex main a0e400c. Commit messages say 'Fixes #ISSUE' until the issue number exists. Nothing has been posted upstream. Every test was checked to fail on main on Dec 19.

Posting order: held-exit-amend, sandbox-restored-hold, streaming-equity-split, bitget-rebate-sign, sandbox-restored-avgpx, time-window-day-names. The two sandbox fixes edit the same files and conflict with each other, so whichever merges second needs a small rebase. Held back and not pushed: delay-phase-reentry (repeats Sireadell's own #2434 pattern) and schema-unknown-node-params (weak).

---

## held-exit-amend

Branch: https://github.com/Sireadell/bytex/tree/sireadell-held-exit-amend

### Issue

TITLE: Amending a bracket exit before its entry fills is sent to the venue, and the exit later goes out at its old price

`ExecutionClientBase.SubmitOrderListAsync` keeps a one-triggers-other list's exits in `_heldChildren` until the entry fills (`src/Bytex.Core/Adapters/ClientBases.cs:205-229` on a0e400c). The venue has never received them. When the strategy amends one in that window (a resting limit entry, a stop tightened as price moves), `OrderCoordinator` routes the `ModifyOrder` straight to the client (`src/Bytex.Core/Engines/OrderCoordinator.cs:280-281`), and the client's `ModifyOrderAsync` is the adapter's, which asks the venue to amend an order it does not hold. The held order is never updated, so `ReleaseHeldChildren` (`ClientBases.cs:236-250`) sends the exit at the price the strategy moved it away from.

This affects every live adapter that uses the base list handling. Related but different: #1073 / #1083 are the simulator's own dormant children; #148 is emulated orders held by the coordinator, which are not in its routed set, so its proposed check does not reach these.

Example: limit buy entry at 50000, stop-loss 45000 and take-profit 55000 held. Strategy amends the stop's trigger to 47000, then the entry fills.
Expected: the stop is sent with trigger 47000 (the last value the strategy set), and no amend is sent to the venue.
Actual: the stop is sent with trigger 45000, and the `ModifyOrder` went to the venue.

Test: `HeldBracketTests.An_exit_amended_while_it_waits_for_its_entry_goes_out_at_the_amended_price` in `tests/Bytex.Core.Tests/Adapters/HeldBracketTests.cs`, driven through the real `OrderCoordinator` (`ExecHarness`).

```text
Failed Bytex.Core.Tests.Adapters.HeldBracketTests.An_exit_amended_while_it_waits_for_its_entry_goes_out_at_the_amended_price [56 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 47000.00
Actual:   45000.00
```

### PR

## What and why

`ExecutionClientBase` holds a bracket's exits until the entry fills, but an amendment to a held exit went to the adapter and on to a venue that never received the order, so the exit was later sent at its old price.

- The base now implements `IExecutionClient.ModifyOrderAsync` explicitly: for an order it is holding, it emits `OrderUpdated` (the engine applies it to the cached order) and does not call the adapter. Every other amendment goes to the adapter's `ModifyOrderAsync` as before. No public surface change.
- `ReleaseHeldChildren` releases the cached order and skips one that closed while it waited. Once amended, the exit is no longer in the coordinator's routed set, so a later cancel is done locally; without the skip the client would still send the cancelled exit when the entry fills.

Closes #ISSUE

## Tests

- `HeldBracketTests.An_exit_amended_while_it_waits_for_its_entry_goes_out_at_the_amended_price` fails without the fix (expected trigger 47000.00, actual 45000.00).
- `HeldBracketTests.An_exit_amended_and_then_cancelled_while_it_waits_is_not_sent_when_the_entry_fills` covers the skip.
- `Bytex.Core.Tests` (1746), `Bytex.Live.Tests` and `PublicSurfaceTests` pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## sandbox-restored-hold

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sandbox-restored-hold

### Issue

TITLE: Sandbox restore: a restored resting order holds balance at the venue, but the engine's account still shows it as free

**What happens**

`SandboxExecutionClient.ConnectAsync` publishes the account (`_exchange.InitializeAccount()`, `src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:243`). Restored orders reach the venue later, in `HandOverRestoredOrders` (`:328-352`), after the engine has reconciled the mass status. `SimulatedExchange.RestoreOrder` takes the order's hold (`src/Bytex.Backtest/SimulatedExchange.cs:357`), but nothing publishes the account again. `OnAccepted` (`:896`) publishes after its hold. `RestoreOrder` does not. So the engine keeps reading the held balance as free. A strategy that sizes from free balance can send orders the venue then refuses. This lasts until some other hold change or fill makes the venue publish.

**Expected vs actual**

Cash account with 100,000 USDT and a restored limit buy of 1 BTC at 29,000 (no fees). The venue holds 1 x 29,000 = 29,000 USDT, so the engine's account should read total 100,000, locked 29,000, free 71,000. It reads locked 0, free 100,000.

**Test**

`A_restored_resting_order_holds_its_balance_in_the_account_the_engine_reads` in `tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs`. It uses the existing harness with a test clock and reconciles the client's own mass status. A quote that does not reach the bid then hands the order over.

```text
   Assert.Equal() Failure: Values differ
Expected: Tuple (100000, 29000, 71000)
Actual:   Tuple (100000, 0, 100000)
     at Bytex.Live.Tests.Sandbox.SandboxExecutionClientTests.A_restored_resting_order_holds_its_balance_in_the_account_the_engine_reads() in tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs:line 424
```

Related but different: #1748 is about the size of the restored hold, not about publishing it.

### PR

## What and why

The paper venue takes the hold for a restored resting order when the order is handed over. That happens after the account was first published, and nothing published it again, so the engine read the held balance as free. `HandOverRestoredOrders` now publishes the venue's account again, once, when it hands over at least one open order after the account was first published.

Closes #ISSUE

## Tests

`A_restored_resting_order_holds_its_balance_in_the_account_the_engine_reads` (tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs) fails without the fix (locked 0, free 100,000) and passes with it (locked 29,000, free 71,000). The test is deterministic: test clock, no waits. The whole `Bytex.Live.Tests` project passes (270 passed, 9 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## streaming-equity-split

Branch: https://github.com/Sireadell/bytex/tree/sireadell-streaming-equity-split

### Issue

TITLE: A streaming backtest cut between two elements of one timestamp keeps two equity points for it, the first marked on half the data

**What happens**

`BacktestEngine.Run` takes one equity sample per timestamp, after every element sharing it has been dispatched (src/Bytex.Backtest/BacktestEngine.cs:326-331 on a0e400c). In a streaming run (`Run(streaming: true)` with more data added later) the call that ends on the last element of its batch samples that timestamp at once, even when the next batch carries more elements at the same timestamp (`AddData` accepts them: only an earlier timestamp is refused). The next call samples the timestamp again. `SampleEquity` (line 560) appends both, so the curve keeps a point marked before that moment's data was complete.

**Expected vs actual**

Perp, no fees, 100 000 USDT. Quote 50 000 at 1000, buy 1 at 1500, quotes 40 000 and then 50 000 at 2000, quote 50 000 at 3000. In one batch the 2000 point is marked after both quotes: equity 100 000 at 1000, 2000 and 3000, max drawdown 0 (the docs: "one point per timestamp of data"). Split after the 40 000 quote, the curve is 100 000, 90 000, 100 000, 100 000 with 2000 twice, and `MaxDrawdown` is 10 000 (10%). Where the caller cut its data changes the result.

**Test**

`EquityCurveDrawdownTests.A_streaming_run_split_inside_a_timestamp_still_gets_one_point_for_it` in tests/Bytex.Backtest.Tests/EquityCurveDrawdownTests.cs.

```text
Failed Bytex.Backtest.Tests.EquityCurveDrawdownTests.A_streaming_run_split_inside_a_timestamp_still_gets_one_point_for_it
  Error Message:
   Assert.Equal() Failure: Collections differ
                                                                                                                  ↓ (pos 2)
Expected: <generated>                                [2025-01-01T00:00:01.0000000Z, 2025-01-01T00:00:02.0000000Z, 2025-01-01T00:00:03.0000000Z]
Actual:   ListSelectIterator<EquityPoint, UnixNanos> [2025-01-01T00:00:01.0000000Z, 2025-01-01T00:00:02.0000000Z, 2025-01-01T00:00:02.0000000Z, 2025-01-01T00:00:03.0000000Z]
                                                                                                                  ↑ (pos 2)
```

With that assertion removed, `MaxDrawdown` fails with `Expected: 0  Actual: 10000.0000`.

**Fix**

Before appending, `SampleEquity` drops trailing samples that carry the same timestamp, so the later, complete sample replaces the early one.

### PR

## What and why

A streaming run (`Run(streaming: true)`) that stops between two elements sharing a timestamp sampled the equity there, and the next call sampled the same timestamp again once the rest of it was dispatched. Both points stayed in the curve, so it held a mark taken on incomplete data and the max drawdown, daily returns and ratios depended on where the caller cut its batches. `SampleEquity` now replaces trailing samples of the same timestamp instead of appending beside them. A run fed in one batch is unchanged.

Closes #ISSUE

## Tests

- `EquityCurveDrawdownTests.A_streaming_run_split_inside_a_timestamp_still_gets_one_point_for_it`: fails without the fix (2000 appears twice in the curve, max drawdown 10 000 instead of 0), passes with it.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## bitget-rebate-sign

Branch: https://github.com/Sireadell/bytex/tree/sireadell-bitget-rebate-sign

### Issue

TITLE: BitgetExecutionClient books a maker rebate as a fee of the same size

Bitget signs a trading fee it charged as a negative number and a maker rebate it paid as a positive one. `BitgetExecutionClient` takes the absolute value of that figure in both places it reads a fee, so a rebate comes out as a commission of the same size, a cost instead of a credit:

- private stream fill: `src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:458` (`Math.Abs(o.Dec("fillFee"))`)
- fill reports (`feeDetail.totalFee` / `fee`): `src/Bytex.Adapters.Bitget/BitgetExecutionClient.cs:1104` (`Math.Abs(fee)`)

The adapter's own comment says the venue reports a fee as a negative number because a fee is something taken away, so a positive number is money paid to the account. The OKX adapter handles the same sign convention by negating (`OkxExecutionClient.cs:429-439`, `:916`), which keeps a rebate a credit.

Example: a USDT-futures maker buy of 0.01 BTC at 50000 (500 USDT notional) with a 0.01% maker rebate. The venue sends `fillFee: "0.05"`.
- expected commission: -0.05 USDT (0.05 paid to the account)
- actual commission: +0.05 USDT

So every rebated fill overstates the cost of trading by twice the rebate, and PnL and balances drift from the venue's.

Tests (tests/Bytex.Adapters.Tests/Bitget/BitgetExecutionClientTests.cs):
`A_maker_rebate_on_the_stream_is_a_credit_and_not_a_fee`, `A_maker_rebate_in_a_fill_report_is_a_credit_and_not_a_fee`

```text
  Failed Bytex.Adapters.Tests.Bitget.BitgetExecutionClientTests.A_maker_rebate_in_a_fill_report_is_a_credit_and_not_a_fee [389 ms]
   Assert.Equal() Failure: Values differ
Expected: -0.05
Actual:   0.05
  Failed Bytex.Adapters.Tests.Bitget.BitgetExecutionClientTests.A_maker_rebate_on_the_stream_is_a_credit_and_not_a_fee [112 ms]
   Assert.Equal() Failure: Values differ
Expected: -0.05
Actual:   0.05
```

### PR

## What and why

Bitget signs a fee it charged as negative and a maker rebate it paid as positive. The stream fill and the fill report both took `Math.Abs` of the venue's figure, so a rebate was booked as a commission of the same size. Both now negate the figure, as the OKX adapter does for the same convention: a charged fee is still a positive commission, and a rebate becomes a negative one (a credit).

Closes #ISSUE

## Tests

`A_maker_rebate_on_the_stream_is_a_credit_and_not_a_fee` and `A_maker_rebate_in_a_fill_report_is_a_credit_and_not_a_fee` in `tests/Bytex.Adapters.Tests/Bitget/BitgetExecutionClientTests.cs` fail without the fix (expected -0.05, actual 0.05). The existing fee tests (negative venue fee becomes a positive commission) still pass, and `tests/Bytex.Adapters.Tests` passes in full.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [ ] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## sandbox-restored-avgpx

Branch: https://github.com/Sireadell/bytex/tree/sireadell-sandbox-restored-avgpx

### Issue

TITLE: Sandbox restore rounds a position's average price to the tick, so the engine and the paper venue disagree on P&L

**What happens**

`SandboxExecutionClient.RestoreVenueState` gives the simulated venue the restored average price unchanged (`_exchange.RestorePosition(..., p.AvgPx)`, `src/Bytex.Live/Sandbox/SandboxExecutionClient.cs:271`). The fill report that opens the engine's position uses `instrument.MakePrice(p.AvgPx)` (`:278`), which rounds to the price increment. An average price is seldom on the tick (0.5 bought at 30,000.01 and 0.5 at 30,000.02 average 30,000.015). So after a restart the engine opens the position at a different price than the venue holds. Every unrealized and realized P&L figure the engine reports for that position is then off from what the venue books.

**Expected vs actual**

Margin account, BTCUSDT with tick 0.01, restored position Long 1 at 30,000.015. The venue's own mass status reports AvgPxOpen 30,000.015. The engine's position should open at 30,000.015. At 30,100.00 it should be up (30,100.00 - 30,000.015) x 1 = 99.985 USDT. Actual: AvgPxOpen 30,000.02 (rounded half to even), unrealized 99.98.

**Test**

`A_restored_position_keeps_an_average_price_that_is_not_on_the_tick` in `tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs`. It uses the existing harness with a test clock and reconciles the client's own mass status.

```text
   Assert.Equal() Failure: Values differ
Expected: Tuple (30000.015, 99.985)
Actual:   Tuple (30000.02, 99.9800000)
     at Bytex.Live.Tests.Sandbox.SandboxExecutionClientTests.A_restored_position_keeps_an_average_price_that_is_not_on_the_tick() in tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs:line 422
```

Not the quantity rounding in #543. That one is about `MakeQuantity`, not the price.

### PR

## What and why

The opening fill for a restored sandbox position now carries the configured average price unrounded. It uses a `Price` whose precision is the larger of the instrument's precision and the scale of the value. That is the price the simulated venue keeps for the position, so the engine and the venue now measure P&L from the same price.

Closes #ISSUE

## Tests

`A_restored_position_keeps_an_average_price_that_is_not_on_the_tick` (tests/Bytex.Live.Tests/Sandbox/SandboxExecutionClientTests.cs) fails without the fix (AvgPxOpen 30,000.02, unrealized 99.98) and passes with it (30,000.015, 99.985). The test is deterministic: test clock, no waits. The whole `Bytex.Live.Tests` project passes (270 passed, 9 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## time-window-day-names

Branch: https://github.com/Sireadell/bytex/tree/sireadell-time-window-day-names

### Issue

TITLE: cond.time.window never opens when its days are written as full weekday names ("saturday,sunday")

## What happens

The catalog describes `cond.time.window`'s `days` parameter as "Comma-separated weekday names." (`src/Bytex.Documents/Catalog/Types/ConditionNodes.cs:151` on main a0e400c). The node compares each entry only with the first three letters of the bar's UTC weekday (`ConditionNodes.cs:480-481`: `DayOfWeek.ToString()[..3]`). An entry written as the weekday's full name, such as `monday` or `Saturday`, matches no day. The window is then never true, any action it gates never fires, and `DocumentValidator` reports nothing because `days` is a free string.

## Expected vs actual

Window 00:00 to 23:59 UTC. The last of 50 one-minute test bars closes on 2025-01-01 00:50, which is a Wednesday.

| days | expected `window:out` | actual |
|---|---|---|
| `mon,tue,wed,thu,fri,sat,sun` | true | true |
| `wed` | true | true |
| `monday,tuesday,wednesday,thursday,friday,saturday,sunday` | true | **false** |
| `Wednesday` | true | **false** |

## Test

`TimeWindowDaysTests.A_day_written_by_its_name_opens_the_window_on_that_day` (theory, four cases) and `A_day_that_is_not_today_keeps_the_window_shut`, in `tests/Bytex.Documents.Tests/TimeWindowDaysTests.cs`. The two full-name cases fail on main:

```text
Assert.Equal() Failure: Values differ
Expected: True
Actual:   False
```

### PR

## What and why

`cond.time.window` documents `days` as comma-separated weekday names, but it matched an entry only against the day's three-letter abbreviation. A day written in full (`saturday`, `Wednesday`) therefore matched nothing, and the window never opened, with no validation finding. Each entry now matches when it equals the day's full English name or its first three letters (case-insensitive). The default `mon,...,sun` behaves as before.

Closes #ISSUE

## Tests

`TimeWindowDaysTests` (new): `A_day_written_by_its_name_opens_the_window_on_that_day` (abbreviations, a single abbreviation, all full names, one capitalised full name) and `A_day_that_is_not_today_keeps_the_window_shut`. The two full-name cases fail without the fix (`Expected: True, Actual: False`). The whole `Bytex.Documents.Tests` project passes (438 tests).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

