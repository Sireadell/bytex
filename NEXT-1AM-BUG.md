# 1 more ByteX bug ready to post (round 64, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 26). Impact: MEDIUM. Rests on Kraken's WebSocket v2 executions docs; not tried with a live key. Merges cleanly with the Kraken cl_ord_id branch (NEXT-1AL) and #5436's branch.

---

## kraken-spot-gap-fills

Branch: https://github.com/Sireadell/bytex/tree/sireadell-kraken-spot-gap-fills

### Issue

TITLE: Kraken spot: a fill made while the private socket is down is never reported, because the executions subscription does not ask for snap_trades

**What happens**
`KrakenExecutionClient.Subscribe` (src/Bytex.Adapters.Kraken/KrakenExecutionClient.cs:238 on 1aa9c57) subscribes to `executions` with `snap_orders = true` only. After a drop, the socket reconnects, gets a new token and subscribes again, and the only thing the venue sends back about the gap is the channel's snapshot. Kraken's WebSocket v2 `executions` snapshot holds open orders (`snap_orders`, default true) and holds the latest fills only when `snap_trades` is true. The `executions` page lists `snap_trades` as default `false` ("If `true`, the last 50 order fills will be included in snapshot"), though its snapshot section says the default snapshot has the latest 50 trades; asking for them explicitly is the safe reading either way. An order that filled during the drop is no longer open, so it is in neither half: no `OrderFilled` is produced, the order stays Accepted in the cache and the position and balance stay wrong. With the default `ReconciliationInterval` of zero nothing else picks it up until a restart.

The client already expects fills to repeat in a snapshot (`_seenTrades` by `exec_id`, and the test `A_fill_the_venue_repeats_is_applied_once` says "The venue sends a snapshot of recent executions when the channel is subscribed"), but never asks for them. The futures client gets the same thing from `fills_snapshot`.

**Expected vs actual**
Order of 0.5 BTC accepted, socket dropped, order fills, socket reconnects. Expected one `OrderFilled` of 0.5 from the reconnection snapshot. Actual: none, because the subscription never asks for the fills.

**Test**
`A_fill_made_while_the_private_socket_was_down_arrives_with_the_reconnection_snapshot` in tests/Bytex.Adapters.Tests/Kraken/KrakenExecutionClientTests.cs. The loopback venue answers the reconnection's subscription the way Kraken does: fills only if `snap_trades` is set.

```text
Failed Bytex.Adapters.Tests.Kraken.KrakenExecutionClientTests.A_fill_made_while_the_private_socket_was_down_arrives_with_the_reconnection_snapshot [1 s]
  Error Message:
   Assert.Single() Failure: The collection was empty
```

Related but different: #3359 and #4329 (duplicate events from repeated executions), #2084 (restated executions).

### PR

## What and why

Closes #ISSUE

The Kraken spot executions subscription now sets `snap_trades = true` beside `snap_orders = true`. After a reconnection the channel's snapshot is the only record of the gap, and without the latest fills in it an order that filled while the socket was down was never reported (it is no longer open, so the open-order half leaves it out too). A fill already seen is still dropped by its `exec_id`, and the engine drops a repeated trade id as before.

## Tests

`A_fill_made_while_the_private_socket_was_down_arrives_with_the_reconnection_snapshot` (tests/Bytex.Adapters.Tests/Kraken/KrakenExecutionClientTests.cs): accepts an order, drops the socket, and has the loopback venue answer the reconnection's subscription as Kraken does (fills only when `snap_trades` is set). It fails on main with `Assert.Single() Failure: The collection was empty` and passes with the fix. The whole Bytex.Adapters.Tests project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
