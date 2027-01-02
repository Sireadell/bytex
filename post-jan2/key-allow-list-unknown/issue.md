`bytex verify-keys` now reports a key's IP restriction as unknown when the venue's key record has no usable allow list field. Bybit, KuCoin and OKX go through `AddAddressCheck` for this (`src/Bytex.Cli/KeyCommands.cs:540` on main 3019939).

Bitget and Gate still read the field straight through `IpList` (`KeyCommands.cs:687` for `ips`, `:767` for `ip_whitelist`). When the field is missing, `IpList` returns an empty string, so the report says `ipRestricted: false` with the warning "no IP restriction; restrict the key to this machine". That states something nobody checked: the key may well be restricted.

**Expected**: `ipRestricted` is null and the check reads "IP restrictions unavailable.", as for the other three venues.
**Actual**: `ipRestricted` is false.

## Test

`Gate_missing_allow_list_is_unknown_not_unrestricted` and `Bitget_missing_allow_list_is_unknown_not_unrestricted` in `BatchTwoKeyReportTests` answer the key lookup with a record that has no allow list field. On main:

```text
Assert.Null() Failure: Value of type 'Nullable<bool>' has a value
Expected: null
Actual:   False
```

Related but different: #136 (JSON array allow lists), #4408 and #4834 (wildcards and padding), #4952 (a key record that is not an object).
