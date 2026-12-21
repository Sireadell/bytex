# ByteX bug hunt: context for a new session (Dec 20, 2026)

Goal: find NEW, real bugs in https://github.com/BYTEX-TRADE/bytex (C#/.NET 10) for the DoraHacks "Bytex Open-Source Trading Engine Hackathon" (entries close Thu 7 Jan 2027, 12:59 AM Lagos). Each bug = one GitHub issue with a failing test and the real failure output, plus one fix PR ("Closes #N"), posted as GitHub user Sireadell. Quality over count: maintainers count each underlying bug once and group repeats.

## Current state
- Upstream main = 1aa9c57 (Engine 1.0.1, released Dec 19). Maintainers fixed 843 of 864 reports themselves and left the issues OPEN. ACKNOWLEDGMENTS.md credits Sireadell.
- Sireadell has posted ~140 issues and ~140 PRs. Newest: #2784-#2793 (Dec 20). Nobody has bounty-accepted or spam labels yet.
- Fork: https://github.com/Sireadell/bytex. Fix branches are named sireadell-<slug>. This branch (sireadell-drafts) holds the drafts files.

## UNPOSTED BATCHES (keep this list current; nothing below is on BYTEX-TRADE yet)
User said Dec 21: none of these have been posted; keep track and keep hunting. Post from the user's own Claude Code session, one drafts file at a time, oldest first.
- Round 18, NEXT-18-BUGS.md: sireadell-gated-pulses, sireadell-restore-dormant-trailing-stop, sireadell-sandbox-cached-quote, sireadell-depth-snapshot-queue
- Round 19, NEXT-19-BUGS.md: sireadell-close-in-flight, sireadell-hyperliquid-market-book-read, sireadell-bitget-spot-amend-old-leg-fill (held, do not post: sireadell-gate-fractional-position)
- Round 20, NEXT-20-BUGS.md: sireadell-node-start-ignores-loadstate, sireadell-view-working-orders
- Round 21, NEXT-21-BUGS.md: sireadell-quote-sized-max-position, sireadell-bybit-order-history-week, sireadell-information-bars-source-bars, sireadell-liquidation-exit-reason
- Round 22, NEXT-22-BUGS.md: sireadell-reset-module-timers, sireadell-binance-stp-decrement (held, do not post: sireadell-cancel-held-exit, sireadell-databento-shared-sequence)
When a batch is posted, move its line to "Already hunted" with the issue/PR numbers.

## Rules (from the user)
- Work from the latest upstream main. Follow CONTRIBUTING.md: one change per PR, deterministic tests (no sleeps, no wall clock, use test clocks/fakes), InvariantCulture, no double for money, any new public member needs an api/*.txt surface update (prefer internal/private).
- Test first: it must FAIL on main; then the fix; the whole test project stays green. Put the real failure message in the issue.
- Before writing up, search ALL open and closed issues and PRs from everyone, with 3+ keyword sets (class, method, symptom). Search again right before posting. Drop anything already reported, fixed or not, even partly.
- Do not repeat a pattern Sireadell already filed for another venue/component (flat position not reported, self-trade dedup, expired-vs-canceled, candle price basis, same-millisecond trade order, month bars = 30 days, week grid anchor, phase re-entry state, partly filled amend, first-page-only reports).
- Show the user each batch as a short list and wait for their one-word "post" before anything goes public. Never ask for their GitHub password or token. Leave issue #720 alone. Don't remind them about submitting on DoraHacks. Keep replies short.

## Commit / issue / PR format
- Branch sireadell-<slug> from upstream main. Commit author: Sireadell <Sireadell@users.noreply.github.com>. Message: `fix(<area>): <what>` / blank / 2-4 lines why / blank / `Fixes #ISSUE` / blank / `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Issue: plain specific title; what happens, file:line on main, expected vs actual with an independent derivation, test name, failure output in a ```text block, under ~250 words. Name related-but-different issues.
- PR: follow .github/pull_request_template.md (What and why with Closes #N, Tests, Checklist).
- Posting per bug: gh issue create -> amend commit "Fixes #ISSUE" to "Fixes #N" -> git push --force-with-lease -> gh pr create --repo BYTEX-TRADE/bytex --head Sireadell:sireadell-<slug> with "Closes #N". About 1 minute apart. No comments on anyone's posts.

## Already hunted on 1.0.1 (rounds 16-17, Dec 20)
- Found and posted: Binance cancel-replace cancel loss, OrderPolicy max position on reversal, SinceHigh drawdown start, Paper checkpoint hedge legs, Paper checkpoint emulated orders, candle-close slippage weighting, Currency.Register vs built-ins, tiered sizing adds, control-channel limits payload, Cache.MergeHistory duplicates, TimeBarAggregator quiet last minute, closePositionsAtEnd with latency, Gate spot empty-side quote.
- Came back clean: vault archive / ArchiveSnapshot, Kraken and KuCoin changed code, S3/Redis/Postgres/KeyValueCacheDatabase/ObjectStore/MarketArchive changes, OrderCoordinator changes.
- Held, not posted: quote-quantity-estimate (report column for quote-sized orders, low impact), historical-week-grid (repeats Sireadell's #1800 pattern), delay-phase-reentry, schema-unknown-node-params.
- Sireadell's #2573 and #2575 looked unfixed in 1.0.1 by code reading (not refiled).

- Round 18 (Dec 20): 4 found, drafts in NEXT-18-BUGS.md, branches pushed, NOT yet posted: flow.gate turns pulses into levels, dormant trailing stop restore throws in PutBack, quote-only sandbox ignores cached quote at connect, depth snapshot short of price zeroes queue ahead (L2 twin of #1262).
- Round 18 came back clean: Core Account securities snapshot and leverage checks, cash multiplier, margin models, Position fill/flip maths, Order transitions and reversal replay, CLI SnapshotCommands and Program.cs changes, BacktestNode chunking and output dedup, VaultHistoricalExecution.

- Round 19 (Dec 21): 3 found, drafts in NEXT-19-BUGS.md, branches pushed, NOT yet posted: act.close sends a second close while the first is working, Hyperliquid market order stays Initialized when its book read fails, Bitget spot old-leg fill confirms an amend. Held: gate-fractional-position (futures position report drops fractional contracts; #1850 partly covers ToQuantity).
- Round 19 came back clean: Hyperliquid price rounding, signing, status mapping, trade dedup, fill paging, candles, funding; Documents DCA/grid/ladder Completed, sizing ceilings, risk.exit CoverResidual/Reprice/Resize, dailyLoss rollover, cooldown persistence, level-node restore guards.

- Round 20 (Dec 21): 2 found, drafts in NEXT-20-BUGS.md, branches pushed, NOT yet posted: node start ignores tradingRuntime.loadState=false, control view omits Submitted/Emulated orders (twin of #827).
- Round 20 came back clean: Live Network (WebSocketClient, HttpClientWrapper, RateLimiter, VenueClock), NodeStore, Bitget data/history/instruments/funding, Gate spot candles/depth/trades/execution. Seen, weak or repeats: BitgetHistory start-boundary bar (#214), other exchanges retrying order POSTs (repeats #1015/#1027), OnLoad throw stops node start (twin of #979).

- Round 21 came back clean: TwapSchedule slicing, OrderSchedule, OrderFactory id reservation and brackets, SpotSellable, volume/value bar split, Tearsheet and Results statistics, OCO shared holds, SubmitList/CancelAll/MassStatus, PaperShutdown, HistoricalExecution/Inputs. Seen but skipped: OrderPolicy modify gaps (#2861, #942), rate window edge off-by-one.

- Round 22 came back clean: ClientBases hold/restore/release, emulated-order modify and release, list denial and routing, MarketDataService 1.0.1 diff (ref counts, snapshot timers, mark-price bars, resubscribe), ModuleHost, Strategy grouped cancels, OUO/OTO changes, RestoreGtdTimers, BinanceHistory paging, Binance data client subscriptions, Tardis scaling and book rebuild, Databento sentinels/206/paging. Weak leads not taken: Binance depth stream gap check (close to #843/#844), Tardis late rows around window start and midnight, Tardis limit with no start.
- Hunting stopped Dec 21 at the user's request after round 22.

## Areas worn out (skip): indicators, caching, data archives and loaders, persistence stores, Kraken/KuCoin, OKX execution, strategy runtime.

## Where to look next (1.0.1 changes not yet checked)
Use `git diff a0e400c 1aa9c57 -- <file>` and hunt only in new/changed code (half-applied fixes, a fix in one path but not its twin):
- src/Bytex.Documents/Runtime/DocumentStrategy.cs and Catalog/Types/FlowNodes.cs, ConditionNodes.cs changes
- src/Bytex.Backtest/BacktestNode.cs, VaultHistoricalExecution.cs, OrderMatchingEngine.cs parts not about slippage
- src/Bytex.Live/Sandbox/SandboxExecutionClient.cs parts not about checkpoints (executable book/quote liquidity)
- src/Bytex.Adapters.Bitget and Hyperliquid execution changes, Gate futures/delivery changes
- src/Bytex.Core/Model/Orders, Positions, Accounts changes (securities balance snapshot)
- src/Bytex.Cli/Program.cs and SnapshotCommands.cs

## Saving usage
3-4 parallel helpers per round, each in its own copy of the repo and its own area, each stopping at its first solid bug or ~45 minutes. Run only the one test project needed while iterating; the full project once per fix.
