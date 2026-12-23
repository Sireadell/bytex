# 2 more ByteX bugs ready to post (round 38 of this session, on Engine 1.0.1)

Branches cut from BYTEX-TRADE/bytex main 1aa9c57. Commit messages say 'Fixes #ISSUE' until the issue number exists. Both tests fail on 1aa9c57 (checked Dec 23). Impact: emulated-bidask-book HIGH, oco-partial-leg-remainder LOW-MEDIUM. Both merge cleanly with the related branches already drafted (emulated-stop-bar-range, ouo-resize-while-pending).

---

## emulated-bidask-book

Branch: https://github.com/Sireadell/bytex/tree/sireadell-emulated-bidask-book

### Issue

TITLE: An emulated BidAsk stop is never released when the strategy is fed the order book instead of quotes

**What happens**

An order held in the `OrderCoordinator` with `emulationTrigger: TriggerType.BidAsk` is judged only on the cached `QuoteTick` (`src/Bytex.Core/Engines/OrderCoordinator.cs:711`), and the emulator does not subscribe to book data at all (`EmulationTopics`, line 551; `OnPriceForEmulation`, line 636). When a strategy is fed L2 book deltas or snapshots and no quotes, the book holds the best bid and ask, but the held order never sees them. It stays `Emulated` however far the market moves through its trigger.

The simulated venue triggers the same stop on the book: `OrderMatchingEngine` sets `_bid`/`_ask` from `book.BestBidPrice`/`BestAskPrice` (line 446) and judges a BidAsk trigger on them (line 1668). docs/concepts/orders.md says a BidAsk trigger "reads the side the order would have to cross - the ask for a buy, the bid for a sell".

**Expected vs actual**

Book-only backtest. Buy stop at 51,000, BidAsk trigger. The book moves 50,000 ask, then 50,500, then 51,100.
- Expected (same as the venue's own stop): released when the ask reaches 51,100 >= 51,000, filled at 51,100, net position 1.
- Actual: the emulated order stays `Emulated` and nothing reaches the venue. The venue-native case of the same test passes.

Impact: a protective emulated stop on a book-fed strategy never fires, so the loss is unbounded.

Related but different: #874 (released too early on a last trade when no quote was seen).

**Test**

`A_bid_ask_stop_is_released_when_the_book_reaches_it_and_no_quote_was_ever_sent` in `tests/Bytex.Backtest.Tests/OrderEmulationTests.cs` (theory; `emulated: False` passes on main, `emulated: True` fails):

```text
Failed Bytex.Backtest.Tests.OrderEmulationTests.A_bid_ask_stop_is_released_when_the_book_reaches_it_and_no_quote_was_ever_sent(emulated: True) [25 ms]
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: Filled
Actual:   Emulated
```

### PR

## What and why

Closes #ISSUE

`OrderCoordinator` judged a `BidAsk` emulation trigger only on the cached quote and did not listen to book data. So a strategy fed by the order book alone never had its emulated BidAsk stop released, while the simulated venue triggers the same stop on the book's best bid and ask.

This change:
- adds the book delta and snapshot topics to what the emulator listens to, so a book update reviews the held orders on that instrument;
- reads a BidAsk trigger from the quote or the order book, whichever is newer (the ask for a buy, the bid for a sell).

Last-trade prices are still not used for a BidAsk trigger (#874 stays fixed).

## Tests

`OrderEmulationTests.A_bid_ask_stop_is_released_when_the_book_reaches_it_and_no_quote_was_ever_sent` (Bytex.Backtest.Tests) runs a book-only backtest with the same stop emulated and at the venue. The emulated case fails on main (the order stays `Emulated`) and passes with the fix. Bytex.Backtest.Tests (1005) and Bytex.Core.Tests (2061) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

---

## oco-partial-leg-remainder

Branch: https://github.com/Sireadell/bytex/tree/sireadell-oco-partial-leg-remainder

### Issue

TITLE: ManageContingentOrders cancels the rest of a partly filled OCO leg when its sibling's cancel comes back

## What happens

With `StrategyConfig.ManageContingentOrders = true`, a partial fill on one OCO leg cancels the other leg, as intended (`Oco_partial_fill_already_cancels_the_sibling`). When the venue confirms that cancel, `ManageContingencies` runs again for the cancelled leg. The leg is now closed, so the OCO case cancels every open linked order, including the leg that started filling. Its remainder is pulled, and the part of the position it was meant to close is left with no working order.

Example: OCO sell exits for 1.000, take-profit 55000 and stop 45000. The take-profit fills 0.250, the stop is cancelled, then the take-profit's other 0.750 is cancelled too.

## Where

`src/Bytex.Core/Trading/Strategy.cs:525-538` (main 1aa9c57), `ContingencyType.Oco`: `if (e is OrderFilled || order.IsClosed)` then `CancelOrder` on every linked order with `IsClosed: false`, whether or not that linked order has filled.

## Expected vs actual

OCO rule: once one leg executes, fully or partly, the other is cancelled and the executing leg keeps working for the rest. So after the stop's cancel returns, no cancel should go out for the take-profit, which stays open with 0.750 left.

Actual: a `CancelOrder` for the take-profit (`O-A`) is sent.

## Test

`StrategyContingencyTests.Oco_sibling_cancel_after_a_partial_fill_leaves_the_filling_leg_working` in `tests/Bytex.Core.Tests/Trading/StrategyContingencyTests.cs` (added in the fix PR).

```text
Failed Bytex.Core.Tests.Trading.StrategyContingencyTests.Oco_sibling_cancel_after_a_partial_fill_leaves_the_filling_leg_working [16 ms]
  Error Message:
   Assert.Empty() Failure: Collection was not empty
Collection: [CancelOrder { CommandId = 24a94caa-9638-41cd-a458-aa44839abd9f, CreatedTime = 2024-01-01T00:00:00.0000000Z, ModuleHostId = TESTER-001, StrategyId = S-001, MarketKey = bx-market:v2/BINANCE/BTCUSDT, ClientId = , ClientOrderId = O-A, VenueOrderId = V-O-A }]
```

Related but different: #232 (rejected/denied legs, OUO resize), #845 (OTO entry partly filled then cancelled), #1072 (simulated venue OCO/OUO on cancel).

### PR

## What and why

Closes #ISSUE

With `ManageContingentOrders`, a partial fill on one OCO leg cancels its sibling. When that cancel was confirmed, `Strategy.ManageContingencies` treated the closed sibling like any closed OCO leg and cancelled every open linked order, including the leg that had started filling. Its remainder was pulled and part of the position was left with no exit.

A leg that closes without being filled now cancels only linked legs with no fill. A leg that has started filling has already won the OCO and keeps working. A fill still cancels every open sibling, and a leg cancelled before anything fills still cancels the other, so `Oco_cancel_of_one_order_cancels_the_other` keeps passing. OUO and OTO handling are unchanged.

## Tests

`StrategyContingencyTests.Oco_sibling_cancel_after_a_partial_fill_leaves_the_filling_leg_working`: OCO pair, leg A fills 0.250 of 1.000, B is cancelled. The test asserts that no `CancelOrder` goes out for A and that A stays open with 0.750 left. It fails on main and passes with the fix. Bytex.Core.Tests (2062) and Bytex.Documents.Tests (635) pass.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
