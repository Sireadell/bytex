## What and why

Closes #ISSUE

With no endpoint configured, `S3ObjectStore` built `s3.{region}.amazonaws.com`, which does not exist for `cn-north-1` and `cn-northwest-1`. A region starting with `cn-` now gets `amazonaws.com.cn`. A configured endpoint is used as before.

## Tests

Theory `S3BoundaryTests.The_default_endpoint_uses_the_dns_suffix_of_the_region` (three China cases and one control).

On main:

```text
Expected: ···"n-north-1.amazonaws.com.cn/two.parts/test"
Actual:   ···"3.cn-north-1.amazonaws.com/two.parts/test"
(and the same for the two other China cases)
```

With the fix, the whole test project: `tests/Bytex.Data.Tests`: passed 476, failed 0, skipped 9. Linux, .NET 10.

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`
