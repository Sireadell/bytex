## What and why

Closes #ISSUE

An HTTP timeout arrives as a `TaskCanceledException`. The handlers that log a failed leverage or account state request let it through, so one slow answer failed the whole connect. Their filter is now `e is not OperationCanceledException || !ct.IsCancellationRequested`, so only the caller's own cancellation stops it. This covers the account state step of 10 clients, the leverage step of Binance, Bitget, Bybit, Gate, Kraken and OKX, and Binance's margin bracket request, plus the same filter in the Gate futures leverage step.

## Tests

`AccountStateTimeoutTests.An_account_state_request_that_times_out_does_not_abort_the_connect` (10 clients), `A_leverage_request_that_times_out_does_not_abort_the_connect` (6 clients) and `A_margin_bracket_request_that_times_out_does_not_lose_the_instrument_list`. `Cancelling_the_connect_still_stops_the_account_state_request` and `Cancelling_the_connect_still_stops_the_leverage_requests` check that a real cancel still stops the connect..

On main:

```text
System.Threading.Tasks.TaskCanceledException : synthetic transport timeout
(17 of 17 timeout cases fail on main; the 11 cancel cases pass on main and with the fix)
```

With the fix, the whole test project: `tests/Bytex.Adapters.Tests`: passed 3026, failed 0, skipped 5 (live). Linux, .NET 10.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
