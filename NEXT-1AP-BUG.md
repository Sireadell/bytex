# 1 more ByteX bug ready to post (round 64, held until Dec 27, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57 (engine code unchanged on latest main 0cc833d). Commit message says 'Fixes #ISSUE' until the issue number exists. The tests fail on 1aa9c57 (checked Dec 26). Impact: MEDIUM. Close to #1640/#1641/#2494 (same file, same header); the issue says how it differs. Duplicate risk is higher than usual.

---

## retry-after-window

Branch: https://github.com/Sireadell/bytex/tree/sireadell-retry-after-window

### Issue

TITLE: HttpClientWrapper sends the next request inside a venue's Retry-After window, so a 429 can become a 418 IP ban

When a venue refuses a request with 429 or 418 and a `Retry-After` longer than the retry policy's `MaxDelay`, `HttpClientWrapper` throws that one request and forgets the wait (`src/Bytex.Live/Network/HttpClientWrapper.cs:320-331` on 1aa9c57: "The caller can decide when to try again outside this policy's window"). No caller does. The next order, cancel or reconciliation read goes out at once, from the same wrapper or from another wrapper on the same `RateLimiter` (Binance keeps a second, non-retrying wrapper for placements on the same limiter, `BinanceCommon.cs:545-548`). With `RetryPolicy.None` the header is not even read, because `RetryDelay` throws before it looks.

Binance's REST limits page: "Repeatedly violating rate limits and/or failing to back off after receiving 429s will result in an automated IP ban (HTTP status 418)", bans "scale in duration for repeat offenders, from 2 minutes to 3 days", and `Retry-After` gives the seconds to wait. So a node that keeps trading after a 429 turns it into a ban, and one that keeps sending during a 418 makes the ban longer, with no way to cancel or close in the meantime.

Expected: after `Retry-After: 120`, a request made inside those 120 s is not sent and fails with the venue's status and body. Actual: it is sent.

Tests in `tests/Bytex.Live.Tests/Network/HttpClientWrapperTests.cs`: `A_request_made_inside_the_venues_Retry_After_window_is_not_sent(418/429)` and `Wrappers_sharing_one_rate_limiter_share_the_venues_Retry_After_window`. The stub answers the first request with the refusal and anything after it with 200.

```text
  Failed Bytex.Live.Tests.Network.HttpClientWrapperTests.Wrappers_sharing_one_rate_limiter_share_the_venues_Retry_After_window [52 ms]
  Error Message:
   Assert.Throws() Failure: No exception was thrown
Expected: typeof(Bytex.Live.Network.VenueHttpException)
  Failed Bytex.Live.Tests.Network.HttpClientWrapperTests.A_request_made_inside_the_venues_Retry_After_window_is_not_sent(status: 418, retryAfter: "120") [4 ms]
  Error Message:
   Assert.Throws() Failure: No exception was thrown
Expected: typeof(Bytex.Live.Network.VenueHttpException)
  Failed Bytex.Live.Tests.Network.HttpClientWrapperTests.A_request_made_inside_the_venues_Retry_After_window_is_not_sent(status: 429, retryAfter: "60") [2 ms]
  Error Message:
   Assert.Throws() Failure: No exception was thrown
Expected: typeof(Bytex.Live.Network.VenueHttpException)
Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 85 ms - Bytex.Live.Tests.dll (net10.0)
```

Related but different: #1640, #1641 and #2494 are about retries of the refused request itself (how long that one request waits). This report is about every later request, from any wrapper sharing the same rate limiter, which still goes out inside the window. #3403 (separate limiters per client) is a different cause.

### PR

## What and why

Closes #ISSUE

A rate refusal's `Retry-After` was used only to decide whether to retry the refused request. Every later request, from the same `HttpClientWrapper` or from another one on the same `RateLimiter`, went straight out inside the window the venue asked for. Binance answers that with a 418 IP ban and makes the ban longer (2 minutes to 3 days) for an IP that keeps sending.

The change, all in `src/Bytex.Live/Network/HttpClientWrapper.cs`:

- `RetryDelay` reads `Retry-After` before it decides to throw, and records the window for a rate-limited answer (429/418). This also covers a transport with `RetryPolicy.None`, which threw before reading the header.
- The window is kept on the `RateLimiter` when there is one (an internal `VenueBackOff`), so every transport spending the same budget honours it. Binance's placement transport and its read transport share one limiter.
- Before each attempt, a request inside a window longer than the policy's `MaxDelay` is refused without being sent, with the venue's own status and body. Inside a shorter window it waits for the rest of it.

No public API change: the new type and property are internal.

## Tests

New in `tests/Bytex.Live.Tests/Network/HttpClientWrapperTests.cs`. Each fails on main because the second request reaches the stub and gets its 200:

- `A_request_made_inside_the_venues_Retry_After_window_is_not_sent(418, "120")` and `(429, "60")`
- `Wrappers_sharing_one_rate_limiter_share_the_venues_Retry_After_window`

No network, no sleeping: the windows are 60 s and longer and the test ends within milliseconds. `Bytex.Live.Tests` (431 passed, 10 skipped) and `Bytex.Adapters.Tests` (2509 passed, 5 skipped) are green, and `dotnet build` is clean.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

