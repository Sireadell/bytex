## What and why

Closes #ISSUE

`ApplyLeverageAsync` caught only the venue's refusal, so a dropped connection, a request that timed out on its own, or an answer that was not JSON failed the whole connect and left the remaining contracts unset. Those are now logged as an error saying the leverage was not confirmed, and the loop goes on. A cancelled connect still stops it.

## Tests

`HyperliquidExecutionClientTests.A_leverage_call_the_network_drops_does_not_stop_the_client_connecting` and `A_leverage_answer_that_is_not_json_does_not_stop_the_client_connecting` (adds `StubResponse.Dropped` to the loopback test server).

On main:

```text
System.Net.Http.HttpRequestException : An error occurred while sending the request.
---- System.Net.Http.HttpIOException : The response ended prematurely. (ResponseEnded)

System.Text.Json.JsonReaderException : '<' is an invalid start of a value.
```

With the fix, the whole test project: `tests/Bytex.Adapters.Tests`: passed 3000, failed 0, skipped 5 (live). Linux, .NET 10.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
