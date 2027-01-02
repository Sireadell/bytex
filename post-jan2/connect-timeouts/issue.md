When a venue is slow, `HttpClient` ends the request with a `TaskCanceledException`. The connect code of most execution clients logs a failed leverage or account state request and carries on, but its filter is `catch (Exception e) when (e is not OperationCanceledException)`. A timeout is an `OperationCanceledException`, so it passes straight through and fails the connect, although the caller never cancelled anything.

This is in the account state step of Binance, Bitget, Bybit, Gate, Hyperliquid, Kraken, Kraken futures, KuCoin, KuCoin futures and OKX, in the leverage step of Binance, Bitget, Bybit, Gate, Kraken and OKX, and in Binance's margin bracket request (for example the account state handlers at `src/Bytex.Adapters.Bybit/BybitExecutionClient.cs:375` and `src/Bytex.Adapters.Hyperliquid/HyperliquidExecutionClient.cs:293` on main 3019939). A margin bracket timeout also loses the instrument list.

**Expected**: a timeout is logged like any other failed request, and only the caller's own cancellation stops the connect.
**Actual**: the connect throws `TaskCanceledException`.

## Test

`An_account_state_request_that_times_out_does_not_abort_the_connect` (a theory over those 10 clients) in `AccountStateTimeoutTests`, and `A_leverage_request_that_times_out_does_not_abort_the_connect` for Binance, Bitget, Bybit, Gate, Kraken and OKX, plus `A_margin_bracket_request_that_times_out_does_not_lose_the_instrument_list`. The handler throws `TaskCanceledException("synthetic transport timeout")` while the connect's own token is not cancelled. On main all 17 cases fail with that exception. The tests that cancel the connect itself pass before and after the fix.

Related but different: #3696 (a cancel request that times out) and #2458 (venue family lookup that times out).
