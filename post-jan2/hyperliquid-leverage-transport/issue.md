On connect, `HyperliquidExecutionClient` sets the configured leverage on every contract (`ApplyLeverageAsync`, called at `src/Bytex.Adapters.Hyperliquid/HyperliquidExecutionClient.cs:124` on main 3019939). Each call catches only `HyperliquidApiException` (`:334`), the venue's own refusal.

Anything else escapes and ends the connect: a dropped connection (`HttpRequestException`), a request that timed out on its own, or an answer that is not JSON, such as a proxy's HTML error page (`JsonException`). One bad answer for one contract leaves the whole client disconnected, and the contracts after it are not set either.

**Expected**: the failure is logged as "not confirmed", the remaining contracts are still set, and the client connects, as it does when the venue refuses.
**Actual**: `ConnectAsync` throws.

## Test

`A_leverage_call_the_network_drops_does_not_stop_the_client_connecting` and `A_leverage_answer_that_is_not_json_does_not_stop_the_client_connecting` in `HyperliquidExecutionClientTests`. On main:

```text
System.Net.Http.HttpRequestException : An error occurred while sending the request.
---- System.Net.Http.HttpIOException : The response ended prematurely. (ResponseEnded)

System.Text.Json.JsonReaderException : '<' is an invalid start of a value.
```

Related but different: #6988 changes what is reported after a refusal, not these failures.
