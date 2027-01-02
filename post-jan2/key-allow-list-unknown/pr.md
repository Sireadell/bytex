## What and why

Closes #ISSUE

Bitget and Gate read the allow list straight through `IpList`, so a key record with no such field was reported as `ipRestricted: false`. Both now go through `AddAddressCheck`, as Bybit, KuCoin and OKX already do, which reports the restriction as unknown when the field is missing or not a string or array.

## Tests

`BatchTwoKeyReportTests.Gate_missing_allow_list_is_unknown_not_unrestricted` and `Bitget_missing_allow_list_is_unknown_not_unrestricted`.

On main:

```text
Assert.Null() Failure: Value of type 'Nullable<bool>' has a value
Expected: null
Actual:   False
```

With the fix, the whole test project: `tests/Bytex.Cli.Tests`: passed 417, failed 0. Linux, .NET 10.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
