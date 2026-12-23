# 1 more ByteX bug ready to post (round 34 of this session, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 23). Impact: HIGH. Note: it edits the same line of OrderCoordinator.Route as flatten-account-client (NEXT-2S), so whichever merges second needs a small rebase.

---

## contingency-cancel-client

Branch: https://github.com/Sireadell/bytex/tree/sireadell-contingency-cancel-client

### Issue

TITLE: OCO/OUO sibling cancel and resize go to the venue's first client, not the client the orders were submitted through

**What happens**

On a node with two execution clients on one venue (for example Binance spot and USD-M futures, both venue `BINANCE`), a strategy submits an OCO or OUO pair through the second client with `clientId`, as docs/integrations/binance.md asks. When one leg fills, `Strategy.ManageContingencies` sends the sibling's `CancelOrder`, or the OUO `ModifyOrder` resize, with no client id (src/Bytex.Core/Trading/Strategy.cs:533, 553, 557, 568, 584; the GTD expiry cancel at :494 does the same). `OrderCoordinator.Route` (src/Bytex.Core/Engines/OrderCoordinator.cs:794) then falls back to venue routing, which holds the first client registered for the venue (:134). That client does not hold the order, so the sibling exit keeps working on the futures account after its partner filled.

**Expected vs actual**

The order's `AccountId` is known from its `OrderSubmitted`/`OrderAccepted`, and exactly one client serves that account, so the cancel and the amend should reach that client. Instead the spot client gets both.

**Test**

`StrategyContingencyTests.Sibling_cancel_and_resize_go_to_the_client_the_pair_was_submitted_through` (tests/Bytex.Core.Tests/Trading/StrategyContingencyTests.cs). The test registers a second client with its own account, submits an OUO pair and an OCO pair through it, fills 0.400 of the OUO leg and all of the OCO leg, and expects the resize (0.600) and the cancel at the second client. Output on 1aa9c57:

```text
Assert.Empty() Failure: Collection was not empty
Collection: [ModifyOrder { ... MarketKey = bx-market:v2/BINANCE/BTCUSDT, ClientId = , ClientOrderId = O-B, VenueOrderId = V-O-B, Quantity = 0.600, Price = , TriggerPrice =  }, CancelOrder { ... MarketKey = bx-market:v2/BINANCE/BTCUSDT, ClientId = , ClientOrderId = O-D, VenueOrderId = V-O-D }]
```

Related but different: #2575 (the cancel owed on arrival drops the client the cancel named), #1280 (OrderSchedule drops the client), #1366 (emulation drops the client).

### PR

## What and why

Closes #ISSUE

A cancel, amend or query of an order that names no client now goes to the one client serving the order's account on that venue, when the order already has an account and exactly one client of the venue serves it. Before, it went to the venue's first client. On a node with Binance spot and USD-M futures, the OCO/OUO sibling cancel and resize and the GTD expiry cancel the strategy base builds name no client, so they reached the spot client and the futures exit kept working.

A command that names a client, an order with no account yet, or an account served by more than one client keeps the old routing.

## Tests

`StrategyContingencyTests.Sibling_cancel_and_resize_go_to_the_client_the_pair_was_submitted_through` fails without the fix (the resize and cancel reach the first client). `RecordingExecutionClient` takes an optional account id so the test can give the second client its own account.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
