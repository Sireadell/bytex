# 1 more ByteX bug ready to post (round 40 of this session, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 23). Impact: MEDIUM.

---

## print-through-stale-depth

Branch: https://github.com/Sireadell/bytex/tree/sireadell-print-through-stale-depth

### Issue

TITLE: Backtest venue still walks book levels a trade print went through, so a buy stop fills below its trigger

On book data plus trade prints, a print beyond the book's best ask (or bid) drags that side of the touch (`OrderMatchingEngine.ProcessTrade`, src/Bytex.Backtest/OrderMatchingEngine.cs:254-266), as the docs say: "a print outside the spread drags the side it went through until the venue quotes again". But `_book` is kept, and `Take` (line 1302) walks it whenever the latest event is not a bar. So a taker after that print fills at offers the print proved were gone, below the ask the venue itself reports. The quote path already drops depth that a newer quote contradicts (lines 218-224, #1693). The trade path does not.

Repro (spot): a book with 1 unit at 100.00, 100.01 and 100.02 (bid 99.99). A buy stop at 100.03 is accepted. Then a buyer prints 1 unit at 100.05.

- Expected: the print drags the ask to 100.05 and triggers the stop. The stop then fills as a market order at that ask, 100.05. The market could not have traded at 100.05 while offers at 100.00-100.02 were still there.
- Actual: the stop fills at 100.00, three ticks below its own trigger.

The same path applies after a bar (from code reading, not tested): with a book from before a bar that moved the price, then a print, takers walk the old book again.

Test: `BookMatchingTests.A_print_through_the_book_leaves_no_depth_behind_it_to_take` (tests/Bytex.Backtest.Tests/BookMatchingTests.cs)

```text
  Failed Bytex.Backtest.Tests.BookMatchingTests.A_print_through_the_book_leaves_no_depth_behind_it_to_take [370 ms]
  Error Message:
   Assert.Equal() Failure: Collections differ
                                                    ↓ (pos 0)
Expected: <generated>                              [100.05]
Actual:   ListSelectIterator<OrderFilled, decimal> [100.00]
                                                    ↑ (pos 0)
```

Related but different: #1693 (stale depth after a contradicting quote, the quote path only), #1438 (a print resetting what was taken from the book).

### PR

## What and why

A trade print beyond the book's best ask or bid drags that side of the touch, but the simulated venue kept the old book, and takers went on walking it. A buy stop triggered by a print at 100.05 therefore filled at an offer of 100.00, below its own trigger. `OrderMatchingEngine.ProcessTrade` now drops the book when a print goes through its touch, as `ProcessQuote` already does for a quote that contradicts it. The next book or quote puts depth back. Prints at or inside the touch, and books built from quotes for `LiveBook`, are unchanged.

Closes #ISSUE

## Tests

`BookMatchingTests.A_print_through_the_book_leaves_no_depth_behind_it_to_take` fails on main: the stop fills at 100.00 instead of 100.05. It passes with the fix. The full `Bytex.Backtest.Tests` suite passes (1004 tests), and so do the sandbox and paper tests in `Bytex.Live.Tests` (69).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
