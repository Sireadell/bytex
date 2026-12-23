# 1 more ByteX bug ready to post (round 43 of this session, on Engine 1.0.1)

Branch cut from BYTEX-TRADE/bytex main 1aa9c57. Commit message says 'Fixes #ISSUE' until the issue number exists. The test fails on 1aa9c57 (checked Dec 23). Impact: LOW. Another account (newgodev) is posting Hyperliquid reports right now (#3612-#3619), so search again right before posting.

---

## hyperliquid-position-leverage

Branch: https://github.com/Sireadell/bytex/tree/sireadell-hyperliquid-position-leverage

### Issue

TITLE: Hyperliquid account state drops the leverage clearinghouseState reports per position, so margin checks run at 1x

**What happens**

`HyperliquidExecutionClient.PublishAccountStateAsync` reads `clearinghouseState`, which reports every position's leverage beside it (`"leverage":{"type":"cross","value":10}` in the repo fixture `HyperliquidPayloads.ClearinghouseState`). The `GenerateAccountState` call (src/Bytex.Adapters.Hyperliquid/HyperliquidExecutionClient.cs:264-274 on 1aa9c57) passes `defaultLeverage: _config.Leverage` and no `leverages`, so that figure never reaches the account.

When `leverage` is left `null` (the default in docs/integrations/hyperliquid.md), the `MarginAccount` stays at its default 1x (src/Bytex.Core/Model/Accounts/Account.cs:180). `MarginAccount.Apply` is built to take "what the venue grants, when it says" (Account.cs:245), but the venue's answer is thrown away. `OrderPolicy` (`CheckMargin` is on by default) then works out margin at 1x.

**Expected vs actual** (fixture account: BTC position on 10x, 486.0 USDC free)

0.01 BTC at 83843 = 838.43 notional. At the venue's 10x, initial margin = 838.43 / 10 = 83.843, which is above the 1/40 floor (20.96). The account computes 838.43, so adding 0.01 BTC is denied with `INSUFFICIENT_MARGIN: 838.43 needed at 1x leverage, 486.0 free` (OrderPolicy.cs:773), though the venue would accept the order.

**Test**

`HyperliquidExecutionClientTests.The_account_state_carries_the_leverage_the_venue_reports_for_a_held_position` (tests/Bytex.Adapters.Tests/Hyperliquid/HyperliquidExecutionClientTests.cs). It connects to the loopback venue, takes the published AccountState, builds a `MarginAccount` from it and asks for the initial margin.

```text
  Error Message:
   Assert.Equal() Failure: Values differ
Expected: 83.843
Actual:   838.430000
```

Related but different: #1945/#1948/#1950 (the configured defaultLeverage left out on Binance/Bybit/OKX; Hyperliquid already passes it), #3353 (leverage setup skips cached instruments).

### PR

## What and why

Closes #ISSUE

`clearinghouseState` reports the leverage each held position is on, but `HyperliquidExecutionClient` published its AccountState without it. With no `leverage` configured, the margin account stayed at 1x, so the order policy asked for the whole notional as margin on assets the account holds at 10x. Orders the venue would take were denied with `INSUFFICIENT_MARGIN`.

The account read now also collects `position.leverage.value` for every held perpetual this client carries and passes it as the AccountState's per-instrument `leverages`. The configured `defaultLeverage` is unchanged. Values below 1 and coins this adapter skips (spot `@N`, builder `xyz:` assets) are left out. When nothing is held, `leverages` stays null, so leverage already known to the account is kept.

## Tests

- `HyperliquidExecutionClientTests.The_account_state_carries_the_leverage_the_venue_reports_for_a_held_position`: uses the recorded clearinghouseState fixture (BTC cross at 10x). It checks that the account built from the published state computes 83.843 initial margin for 0.01 BTC at 83843, not 838.43, and that the state reports 10x for BTC-PERP. It fails on main.
- The whole `Bytex.Adapters.Tests` project passes (2510 passed, 5 skipped).

- [x] New behaviour is covered by tests, or a bug fix comes with a test that fails without it
- [x] `dotnet build` is clean and `dotnet test` passes locally
- [ ] Not applicable (documentation, comments, build scripts only), because:

## Checklist

- [x] Deterministic event ordering is preserved (tradingRuntime, engines, clock, matching)
- [x] No `double`/`float` arithmetic on prices, quantities or balances
- [ ] Public contract or architectural change has a note under `docs/design/`
- [ ] New dependencies are in `Directory.Packages.props` and `THIRD-PARTY-NOTICES.md`

