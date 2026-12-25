# 1 more ByteX bug ready to post (round 49, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 25). Impact: LOW. Caveat: it bounds the backward walk that Sireadell's #1019/#1031 asked for, so a maintainer may read it as unfinished #1019.

---

## databento-weekend-history

Branch: https://github.com/Sireadell/bytex/tree/sireadell-databento-weekend-history

### Issue

TITLE: DatabentoHistory.FetchBarsAsync returns no bars on a weekend for one-second bars or a limit of 1

## What happens

With no `start` (the newest bars), `DatabentoHistory.FetchBarsAsync` walks backwards in adjoining ranges, "through market closures" as its comment says. It stops after ten pages (`page >= 9 + take / 10_000`), and each page is at most 10,000 intervals. For fine bars or a small limit, ten pages cover less than a weekend, so the helper returns an empty or short list on Saturday and Sunday.

- One-minute bars, `limit: 1`: pages of 2, 4, ..., 1024 intervals = 2,046 minutes (34.1 h).
- One-second bars, no limit (one page of 1000): 1001 + 2002 + 4004 + 8008 + 6 × 10,000 = 75,015 s (20.8 h).

CME Globex is closed from Friday 22:00 UTC to Sunday 23:00 UTC (49 h), so neither search reaches Friday's last bars.

Where: `src/Bytex.Adapters.Databento/DatabentoHistory.cs:69-85` on 1aa9c57.

## Expected vs actual

Asked on Sunday 2024-01-07 18:00 UTC, with bars only up to Friday 22:00 UTC:

- Expected: the newest 1 one-minute bar, and the newest 1000 one-second bars, the last closing at Friday 22:00 UTC.
- Actual: 0 bars after 10 requests in both cases.

Impact: LOW. A strategy that warms up or reads the last close from Databento history over a weekend gets nothing, with no error.

## Repro

Test `DatabentoDataClientTests.Newest_bars_are_found_across_a_weekend_closure` in `tests/Bytex.Adapters.Tests/Databento/DatabentoDataClientTests.cs` (in the fix PR). The stub returns only bars that open inside the requested range.

```text
  Failed Bytex.Adapters.Tests.Databento.DatabentoDataClientTests.Newest_bars_are_found_across_a_weekend_closure(aggregation: Second, limit: null) [138 ms]
   0 of the newest 1000 Second bars after 10 requests; the newest closed at Friday 22:00 UTC
  Failed Bytex.Adapters.Tests.Databento.DatabentoDataClientTests.Newest_bars_are_found_across_a_weekend_closure(aggregation: Minute, limit: 1) [14 ms]
   0 of the newest 1 Minute bars after 10 requests; the newest closed at Friday 22:00 UTC
```

Related but different: #1019 (the backward walk this bounds), #940 (KuCoin futures has no walk-back at all).

### PR

## What and why

Closes #ISSUE.

With no `start`, `DatabentoHistory.FetchBarsAsync` stopped after ten backward pages. For one-second bars, or one-minute bars with `limit: 1`, ten pages cover 21 h or 34 h, less than a weekend (CME is closed for 49 h), so it returned no bars on Saturday and Sunday.

The search now stops only once it has made those pages AND spanned four days, the longest routine closure (a weekend next to a holiday). Each request is still capped at 10,000 intervals, so the cost per request is unchanged. Empty ranges carry no rows. Requests that give a `start`, and daily or hourly bars, behave as before.

## Tests

- New: `DatabentoDataClientTests.Newest_bars_are_found_across_a_weekend_closure` (one-minute `limit: 1`, and one-second default page). Without the fix both cases return 0 bars after 10 requests.
- `dotnet test tests/Bytex.Adapters.Tests`: Passed 2511, Failed 0, Skipped 5.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

