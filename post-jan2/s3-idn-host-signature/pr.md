## What and why

Closes #ISSUE

`SigV4` signed `uri.Host`, which is the Unicode form of an international domain name, while `HttpClient` sends the punycode form in the `Host` header. It now signs `uri.IdnHost` for a DNS name, so the signed host is the one on the wire. IP addresses and ASCII names are unchanged.

## Tests

`SigV4HostTests.An_international_endpoint_is_signed_under_the_host_name_that_is_sent`.

On main:

```text
Assert.Equal() Failure: Strings differ
Expected: ..."amz-date, Signature=d8449f68e2bd505d86aeb"...
Actual:   ..."amz-date, Signature=95b6df9dacff23d0c5bf9"...
```

With the fix, the whole test project: `tests/Bytex.Data.Tests`: passed 473, failed 0, skipped 9. Linux, .NET 10.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
