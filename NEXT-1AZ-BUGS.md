# 2 more ByteX bugs ready to post (round 77, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit messages say 'Fixes #ISSUE' until the issue number exists. Each new test fails on 1aa9c57 (checked Dec 27). Both LOW, no exchange keys needed.

- rollover-cash-account: a cash (spot) backtest venue with rolloverInterest configured charges daily interest on spot holdings, though a cash account borrows nothing. Funding already skips cash accounts.
- control-reply-left-behind: the node control channel queues every reply on one shared outbox, so a host that connects after another dropped can read the earlier host's stale status as its own.

---

## rollover-cash-account

Branch: https://github.com/Sireadell/bytex/tree/sireadell-rollover-cash-account

### Issue

TITLE: Rollover interest is charged on spot holdings in a cash account, which borrows nothing

`RolloverInterestModule` (the built-in `rolloverInterest` venue behaviour, R8.19) charges every open position on the venue at each rollover, whatever the account type. A cash account pays for what it buys in full and cannot go short, so a spot holding there borrows nothing - yet it pays the long daily rate every day it is held.

Where (1aa9c57):
- `src/Bytex.Backtest/SimulationModule.cs:199` `ChargeOnce` loops over `venue.OpenPositions` with no account check.
- `src/Bytex.Backtest/SimulatedExchange.cs:1808` `ModuleState.OpenPositions` lists cash-account spot holdings too (`ApplyFillToAccount` updates `_positions` for both account types).
- Cash is the default: `SimulatedVenueConfig.AccountType` (`SimulatedExchange.cs:25`) and `BacktestVenueConfig.AccountType` (`BacktestNode.cs:51`). A venue that copies the `modules` example in docs/concepts/backtesting.md and does not set `accountType` is a cash venue.

The module's own docs say interest is "how a venue charges for the money behind a leveraged position", and "both sides normally pay, because both borrow". Funding already refuses cash accounts (`SimulatedExchange.cs:461`) for the same reason.

Expected vs actual: cash account, buy 1 BTCUSDT spot at 50,000, hold across the 22:00 rollover with rates 0.0002/0.0002. Nothing is borrowed, so the charge should be nothing. The run charges 1 x 50,000 x 0.0002 = 10 USDT, and does so again every day.

Test: `SimulationModuleTests.A_cash_account_holding_spot_borrows_nothing_and_is_charged_no_interest` (tests/Bytex.Backtest.Tests/SimulationModuleTests.cs)

```text
Failed Bytex.Backtest.Tests.SimulationModuleTests.A_cash_account_holding_spot_borrows_nothing_and_is_charged_no_interest [223 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [ModuleCharge { Module = rolloverInterest, Amount = -10.00000000 USDT, Reason = rollover interest on 1.000 bx-market:v2/SIM/BTCUSDT at 0.0002 for 2025-01-01, EventTime = 2025-01-01T22:00:01.0000000Z }]
```

Related but different: #3481 (rollover on a hedging venue charged on the net position), #1809 (missed rollover time), #1048 (rollover using the next tick), #4259 (Reset keeps module charges).

### PR

## What and why

`RolloverInterestModule` charged every open position at each rollover, so a spot holding in a cash account (the venue's default account type) paid daily borrow interest on money it never borrowed. The module now charges nothing when the venue is a cash account, the same rule funding already follows (`ProcessFundingRate` returns early for cash accounts). The rollover day still advances, so nothing is charged later for days held on a cash account.

The check goes through an internal `BorrowsNothing` flag on the venue's module state (`ModuleState` becomes `internal` instead of `private`), so `ISimulatedVenueState` and the public API are unchanged.

Closes #ISSUE

## Tests

`SimulationModuleTests.A_cash_account_holding_spot_borrows_nothing_and_is_charged_no_interest` buys 1 BTCUSDT on a cash venue with rollover interest set and holds it across the rollover. Before the fix it fails with a 10 USDT charge (1 x 50,000 x 0.0002). With the fix, no charge. The margin-account rollover tests are unchanged and pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## control-reply-left-behind

Branch: https://github.com/Sireadell/bytex/tree/sireadell-control-reply-left-behind

### Issue

TITLE: Control channel gives the next host the answer to a command sent by a host that already disconnected

**What happens.** `NodeControlServer` builds each answer (`status`, `view`, `strategies`) on the node's loop some time after the command arrives, then puts it on one outbox that every connection shares (`src/Bytex.Live/Control/NodeControl.cs:250`, `:821`, `:862`). The writer for the current connection sends everything in that outbox (`:584`). Say a host sends a command and disconnects before the answer is built, for example a script that sends `halt` or `status` and exits. The answer stays in the outbox, and the next host to connect receives it as if it were the reply to its own command.

**Expected vs actual.** Design note 0009 says `halt` is "answered with a `status` once it is" in force. The handler's own comment (`:658`) says "the status a host reads back is never the one from before its own command". Test sequence: host A sends `status` and disconnects. Host B connects and sends `halt`. The loop then runs A's status (built before the halt), the halt, and B's status, in that order. B reads A's status first, which says `halted: false`. So B is told its halt did not take effect.

**Impact (LOW).** After a dropped connection or a one-shot script, a supervisor can read stale state. It may see `halted: false` right after a halt, or old limits right after `limits`, and decide based on that.

**Test.** `NodeControlTests.A_host_that_connects_after_another_left_reads_its_own_answers_and_not_the_one_left_behind` in `tests/Bytex.Live.Tests/NodeControlTests.cs`. To make the order deterministic, it holds the node's loop until host B has its `hello`. The channel serves one host at a time, so B's `hello` proves that A's session is over.

```text
  Failed Bytex.Live.Tests.NodeControlTests.A_host_that_connects_after_another_left_reads_its_own_answers_and_not_the_one_left_behind [285 ms]
  Error Message:
   the status a host reads after its halt is the one from before it, left behind by an earlier host
```

Related but different: #4636 (a client-side write race), #4271 (a view reply lost to a serialization failure).

### PR

## What and why

Closes #ISSUE

The control server builds an answer (`status`, `view`, `strategies`) on the node's loop after the command arrives, then puts it on an outbox that every connection shares. If the host that asked has disconnected, the next host to connect reads that answer as its own. For example, the status it gets after its halt is one built before the halt.

Each queued message now records the connection it answers. The server notes that connection when it handles the command, or sends the heartbeat. A writer skips answers meant for another connection. Events and `bye` are still sent to whoever is connected. All changes are private to `NodeControlServer`; no public API changes.

## Tests

- `NodeControlTests.A_host_that_connects_after_another_left_reads_its_own_answers_and_not_the_one_left_behind`: host A asks for a status and disconnects while the node's loop is held. Host B connects, halts, and checks the first status it receives. On main that status is A's and says `halted: false`. With the fix B gets its own status, which says `halted: true`.
- `dotnet test tests/Bytex.Live.Tests`: 429 passed, 10 skipped.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
