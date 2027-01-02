# ByteX bug hunt: context for a new session (Dec 20, 2026)

Goal: find NEW, real bugs in https://github.com/BYTEX-TRADE/bytex (C#/.NET 10) for the DoraHacks "Bytex Open-Source Trading Engine Hackathon" (entries close Thu 7 Jan 2027, 12:59 AM Lagos). Each bug = one GitHub issue with a failing test and the real failure output, plus one fix PR ("Closes #N"), posted as GitHub user Sireadell. Quality over count: maintainers count each underlying bug once and group repeats.

## Current state
- Upstream main = 1aa9c57 (Engine 1.0.1, released Dec 19). Maintainers fixed 843 of 864 reports themselves and left the issues OPEN. ACKNOWLEDGMENTS.md credits Sireadell.
- Sireadell has posted ~140 issues and ~140 PRs. Newest: #2784-#2793 (Dec 20). Nobody has bounty-accepted or spam labels yet.
- Fork: https://github.com/Sireadell/bytex. Fix branches are named sireadell-<slug>. This branch (sireadell-drafts) holds the drafts files.

## UNPOSTED BATCHES (keep this list current; nothing below is on BYTEX-TRADE yet)
- Dec 23, 27 bugs from the main task thread's rounds 24-43, in this posting order: NEXT-3M-BUGS.md, NEXT-2N-BUGS.md, NEXT-2O-BUGS.md, NEXT-3P-BUGS.md, NEXT-2Q-BUGS.md, NEXT-1R-BUG.md, NEXT-2S-BUGS.md, NEXT-1T-BUG.md, NEXT-2U-BUGS.md, NEXT-2V-BUGS.md, NEXT-1W-BUG.md, NEXT-2X-BUGS.md, NEXT-2Y-BUGS.md, NEXT-1Z-BUG.md, NEXT-1AA-BUG.md. User said "post" Dec 23 05:19Z.
- Held, not to post: cache-queue-upsize (own #2237 twin), ema-cross-close-in-flight, restored-entry-cancel-exits (#782 restart variant), atr-tiny-ranges, custom DataType topic.

- Dec 27 evening, NEXT-D27-BUGS.md: sireadell-tier-account-position (not posted).
- Dec 27 night, NEXT-D27L-BUGS.md: sireadell-paper-checkpoint-start-retry, sireadell-held-trailing-release-basis, sireadell-warmup-end-tied-live-bar (not posted).
- Dec 27 night, NEXT-D27K-BUGS.md: sireadell-modify-overtake-routed, sireadell-crossed-resting-depth, sireadell-held-take-profit-bar-move (not posted). Held: sireadell-self-transition-reentry (phase re-entry pattern).
- Dec 27 night, NEXT-D27J-BUGS.md: sireadell-lit-take-profit-post-only, sireadell-opening-equity-unpriced-holding (not posted).
- Dec 27 night, NEXT-D27I-BUGS.md: sireadell-exit-denied-stop, sireadell-shutdown-close-rate, sireadell-cap-held-orders, sireadell-hedging-leg-tier, sireadell-post-only-maker-fee-hold, sireadell-reprice-missing-target-level, sireadell-cross-market-trigger-tick (not posted). Held: sireadell-sandbox-instrument-redefine (#5834 pattern).
- Dec 27 evening, NEXT-D27H-BUGS.md: sireadell-fill-before-account-state, sireadell-order-atr-offset-warmup, sireadell-twap-parent-venue-max (not posted).
- Dec 27 evening, NEXT-D27G-BUGS.md: sireadell-spot-base-fee-position, sireadell-reconcile-replaced-leg-trade, sireadell-exit-phase-exits, sireadell-cap-working-entries (not posted).
- Dec 27 evening, NEXT-D27F-BUGS.md: sireadell-twap-cancel-resting-slice, sireadell-count-bars-restart, sireadell-sampled-warmup-span (not posted). Held: sireadell-volume-bar-replay (#3694 pattern).
- Dec 27 evening, NEXT-D27E-BUGS.md: sireadell-scale-out-dust (not posted).
- Dec 27 evening, NEXT-D27D-BUGS.md: sireadell-sizing-max-notional, sireadell-flatten-worked-order (not posted). Held: sireadell-exposure-settlement-units (#779 pattern).
- Dec 27 evening, NEXT-D27C-BUGS.md: sireadell-cap-instrument-per-strategy, sireadell-paper-connect-on-loop, sireadell-example-range-wired-bars (not posted).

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

- Round 18 (Dec 20): 4 found, drafts in NEXT-18-BUGS.md, branches pushed, posted Dec 21: flow.gate turns pulses into levels, dormant trailing stop restore throws in PutBack, quote-only sandbox ignores cached quote at connect, depth snapshot short of price zeroes queue ahead (L2 twin of #1262).
- Round 18 came back clean: Core Account securities snapshot and leverage checks, cash multiplier, margin models, Position fill/flip maths, Order transitions and reversal replay, CLI SnapshotCommands and Program.cs changes, BacktestNode chunking and output dedup, VaultHistoricalExecution.

- Round 19 (Dec 21): 3 found, drafts in NEXT-19-BUGS.md, branches pushed, posted Dec 21: act.close sends a second close while the first is working, Hyperliquid market order stays Initialized when its book read fails, Bitget spot old-leg fill confirms an amend. Held: gate-fractional-position (futures position report drops fractional contracts; #1850 partly covers ToQuantity).
- Round 19 came back clean: Hyperliquid price rounding, signing, status mapping, trade dedup, fill paging, candles, funding; Documents DCA/grid/ladder Completed, sizing ceilings, risk.exit CoverResidual/Reprice/Resize, dailyLoss rollover, cooldown persistence, level-node restore guards.

- Round 20 (Dec 21): 2 found, drafts in NEXT-20-BUGS.md, branches pushed, posted Dec 21: node start ignores tradingRuntime.loadState=false, control view omits Submitted/Emulated orders (twin of #827).
- Round 20 came back clean: Live Network (WebSocketClient, HttpClientWrapper, RateLimiter, VenueClock), NodeStore, Bitget data/history/instruments/funding, Gate spot candles/depth/trades/execution. Seen, weak or repeats: BitgetHistory start-boundary bar (#214), other exchanges retrying order POSTs (repeats #1015/#1027), OnLoad throw stops node start (twin of #979).

- Round 21 came back clean: TwapSchedule slicing, OrderSchedule, OrderFactory id reservation and brackets, SpotSellable, volume/value bar split, Tearsheet and Results statistics, OCO shared holds, SubmitList/CancelAll/MassStatus, PaperShutdown, HistoricalExecution/Inputs. Seen but skipped: OrderPolicy modify gaps (#2861, #942), rate window edge off-by-one.

- Round 22 came back clean: ClientBases hold/restore/release, emulated-order modify and release, list denial and routing, MarketDataService 1.0.1 diff (ref counts, snapshot timers, mark-price bars, resubscribe), ModuleHost, Strategy grouped cancels, OUO/OTO changes, RestoreGtdTimers, BinanceHistory paging, Binance data client subscriptions, Tardis scaling and book rebuild, Databento sentinels/206/paging. Weak leads not taken: Binance depth stream gap check (close to #843/#844), Tardis late rows around window start and midnight, Tardis limit with no start.
- Hunting stopped Dec 21 at the user's request after round 22.

- Posted Dec 21 (issue/PR), round 18: gated-pulses #3000/#3001, restore-dormant-trailing-stop #3004/#3005, sandbox-cached-quote #3008/#3009, depth-snapshot-queue #3010/#3011.
- Posted Dec 21, round 19: hyperliquid-market-book-read #3014/#3015, bitget-spot-amend-old-leg-fill #3016/#3017. close-in-flight skipped (already reported as #2992/#2993). Still held: gate-fractional-position.
- Posted Dec 21, round 20: node-start-ignores-loadstate #3020/#3021, view-working-orders #3022/#3023.
- Posted Dec 21, round 21: quote-sized-max-position #3026/#3027, bybit-order-history-week #3030/#3031, information-bars-source-bars #3032/#3033, liquidation-exit-reason #3036/#3038.
- Posted Dec 21, round 22: reset-module-timers #3042/#3043, binance-stp-decrement #3046/#3047. Still held: cancel-held-exit, databento-shared-sequence.
- Posted Dec 21 (NEXT-2H-BUGS.md): cancelled-timer-same-instant #3062/#3063 (may need a small rebase with #3043), tardis-newest-limit #3064/#3065.

- Posted Dec 22, round 23: session-open-window #3451/#3452, bitget-overlapping-spot-amend #3454/#3455.
- Posted Dec 22, round 24: session-tick-time #3456/#3457, sandbox-mark-index-stops #3458/#3459, held-oto-child-gtd-expiry #3461/#3462, gate-internal-trades #3463/#3464, gate-futures-fill-ms #3465/#3466.
- Posted Dec 22, round 25: binance-usdm-algo-orders #3469/#3470, bybit-option-reduce-only #3471/#3472, query-order-answer-off-loop #3474/#3475, hyperliquid-market-order-report #3476/#3477.
- Posted Dec 22, round 26: oto-child-stale-margin-hold #3479/#3480, hedged-rollover-legs #3481/#3482, okx-trades-all #3483/#3484, commission-rounds-notional-first #3485/#3486.
- Posted Dec 22, round 27: net-exposure-negative-price #3487/#3488, l1-book-snapshot-deltas #3489/#3490, transition-on-inactive-node #3491/#3492, schema-required-objects #3493/#3494.
- Posted Dec 22, round 28: gtd-expiry-without-data #3495/#3496, ladder-level-below-minimum #3497/#3498.
- Posted Dec 22, round 29: fault-in-hook-stays-faulted #3499/#3500, position-bars-held-warmup #3501/#3502.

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

- Round 24 (Dec 22, on 9a6856b): 5 found, drafts in NEXT-24-BUGS.md, branches pushed: cond.time.session reads the bar time on tick frames, paper venue never gets mark/index prices for reference stops, held OTO child ignores its GTD, Gate perpetual publishes internal (insurance/ADL) trades, Gate futures streamed fills lose the millisecond. Held: stop-limit-continuous-remainder-taker (near #2137).
- Round 24 came back clean: Documents flow nodes (timer, counter, latch, gate, completeRun), condition nodes (compare, inBand, not, once, all/any, pinBar, engulfing, afterBars, holdFor), DocumentStrategy 1.0.1 changes; backtest reduce-only clamp, FOK/IOC, post-only, stop-market gaps, trailing triggers, market-to-limit; sandbox book/queue fills, stop on book, modifies, reconnect; Gate futures size sign, reduce_only, text ids, amend, cancel, leverage, multipliers, dated expiry/fees, funding fields, bar parsing.
- Round 24 repeats seen: restored warm-up re-fires an action trigger (#3107), flow.delay growth (#3268), crossing limit remainder on trade print (#2137), OUO partials on margin (#232), Gate futures iceberg (#3054), Gate cancel-all no side (#3006 pattern).

- Round 25 (Dec 22, on 9a6856b): 4 found, drafts in NEXT-25-BUGS.md, branches pushed: Binance USD-M conditional orders still sent to /fapi/v1/order instead of /fapi/v1/algoOrder, Bybit option reduce-only sent without reduceOnly, QueryOrder answer applied off the runtime thread, Hyperliquid venue market order reported as Gtc limit.
- Round 25 came back clean: Bybit amend/cancel/private handlers/instruments/candles/books; Binance listenKey reconnect, ACCOUNT_UPDATE, futures amend PUT, order-report expiry; Hyperliquid bbo/l2Book/activeAssetCtx, instruments, clearinghouseState, order/fill report filters; Live ReconcileAsync paths, StartHalted, DispatchingExecutionSink, Halt/Resume guards.
- Round 25 repeats or weak: cached open order never closed when the venue list drops it (#278), Binance futures fills >7 days (#1855/#1938 pattern), Bybit cancel-all other strategies (#3006), Bybit orderLinkId length, spotBorrow in walletBalance. Note: Binance trailing callbackRate ceiling is now 20 for algo orders, so PR #1586's cap of 10 is too strict.
- Tip for helpers: prove a test on main with a patch file, not git stash (worktrees share one stash).

- Round 26 (Dec 22, on 9a6856b): 4 found, drafts in NEXT-26-BUGS.md, branches pushed: released OTO child keeps an opening-margin hold, rollover interest charged on net position on hedging venues, OKX live trades from the aggregated trades channel, CalculateCommission rounds notional before the rate. Held: bitget-futures-amend-original-cancel (futures twin of #886).
- Round 26 came back clean: Bitget futures place-order fields, private order/account streams, position reports, cancel marginCoin; OKX books sequence, tickers/mark/index/funding, candle confirm, instruments, history paging; Core Price/Quantity/Money parse/format, MakePrice/MakeQuantity, Notional/SettlementValue, InstrumentJson; backtest partial-fill re-reservation, Modify affordability, cash holds, inverse funding, CheckMargin triggers.

- Round 27 (Dec 22, on 9a6856b): 4 found, drafts in NEXT-27-BUGS.md, branches pushed: NetExposure negative below-zero price nets against other instruments, L1 book from a snapshot deltas batch keeps the worst level, validator accepts a transition on a node outside its source phase, exported schema requires defaulted object params.
- Round 27 came back clean: Cli outside Program/SnapshotCommands (many repeats), Portfolio UpdateAccount/margins/realized PnL/hedged NetPosition, OrderBook L2/L3 ops and SimulateFills, BarWindow, validator port/cycle/int/enum rules. Lead for later: Order.ApplyFilled LeavesQuantity on quote-quantity orders (#86 covers backtest only); DataType.Topic uses Type.Name.

- Round 28 (Dec 22, on 9a6856b): 2 found, drafts in NEXT-28-BUGS.md, branches pushed: backtest GTD/DAY orders expire only when data arrives, act.ladder sends levels below the instrument minimum.
- Round 28 came back clean: Core Model/Orders and Commands (quote-quantity LeavesQuantity is PR #2541), act.order/bracket/trail/moveStop/modify/cancel/scaleOut, Sizing modes, risk.maxPositions, TestClock ordering, BacktestEngine bounds, History() bounds, TimeBarAggregator stamping.
- Yield is dropping (rounds 24-28: 5, 4, 4, 4, 2).

- Round 29 (Dec 22, on 9a6856b): 2 found, drafts in NEXT-29-BUGS.md, branches pushed: Component.Fault() from a lifecycle hook is undone, data.position barsHeld counts warm-up bars for an adopted position.
- Round 29 came back clean: backtest Models.cs (fees, fill model, latency), SimulationModule plumbing, BacktestBatch and BacktestSearch; MessageBus, Identifiers, TradingRuntime lifecycle; data.* nodes, ind.math/zscore, level.fib/pinned/prevBar/range, indicator warm-up lengths.
- Dec 22: user made the hackathon TRACKS the priority over bug hunting. Bug hunting paused after round 29.

- Dec 23: main task thread ran rounds 24-43 (twins of half-applied 1.0.1 fixes, docs vs code, two-client nodes, emulation, book/mark data). Yield near zero by rounds 41-43. User said stop hunting Dec 23 05:11Z.

## Dec 24-25 update
- Posted Dec 24: OKX cancel-all trade mode #4041/#4042, Binance spot emptied balance #4043/#4044.
- Posted Dec 25: Databento weekend history #5117/#5118, VenueClock offset after a limiter/retry wait #5119/#5120, Bitget spot cancel-replace "failure" #5121/#5122, Gate delivery cancel by text id #5123/#5124, Binance COIN-M algo orders #5355/#5356 (stacked on #3470), Binance depth snapshot weight #5357/#5358, cross-market trigger notional #5359/#5360, Bybit option conditional orders #5361/#5362, catalog bars revisions #5363/#5364, Gate spot market FOK #5365/#5366.
- Checked clean Dec 24-25: account modes on every venue, instrument lifecycle, cache retention, invariant fuzz of the backtest (9,000 runs), chunked vs single backtests, serializer round trips (75 types), Postgres/S3 stores, Hyperliquid execution, Binance spot, Bybit spot, Bitget futures triggers / OKX algos / Gate futures price orders (not implemented, refused locally).
- Split from Dec 25: the hunt run from Claude Duet covers EXCHANGE ADAPTERS (src/Bytex.Adapters.*). A Claude Code hunt should stay in the non-adapter projects (Core, Backtest, Live outside adapters, Documents, Indicators, Data, Persistence, Cli) so the two never file the same bug.

## Dec 27 evening (Claude Duet thread, 10 helpers)
- Found 1: tiered margin tier counted from the ordering strategy's own positions only (NEXT-D27-BUGS.md).
- Came back clean or already filed: Binance USD-M/COIN-M futures, Bybit linear/inverse, OKX derivatives/positions/fees, Kraken and KuCoin futures (exhausted), cross-adapter fix twins, every config option (ManageExternalOrders is in #5809), Portfolio/Position accounting (3,000-sequence fuzz clean), paper vs backtest venue (same engine), Documents nodes (hedging position ids #3821, restart histories #1035-1037), OrderPolicy/emulation/TWAP.
- Weak leads: backtest BookType never read (design, 22 tests rely on depth walk), document Fees never applied, loss-limit Flatten single close above MaxQuantity (near #924/#1103), level.swing pulses on faster series, Kraken open_orders qty, KuCoin isActive stops, Bybit spot cancel orderFilter after trigger.
- Ranking Dec 27 by issues filed: newgodev 482, slx202 377, astrorehan 303, Sireadell 278.
- Dec 27 third wave: found 3 (NEXT-D27C-BUGS.md). Clean: validator vs runtime param specs (scripted, all match), error-path partial state in Core/Backtest/Live, strategy scoping elsewhere. Leads for later: StopAsync/AbandonStartAsync disconnect off the loop and start-up reconciliation reading the paper engine off the loop (siblings of paper-connect-on-loop), NodeBase.Affordable uses strategy position not account net, act.dca negative safety price (denied, low impact), example.oncePerSession midnight bar (repeats #857/#2468).
- Dec 27 wave 4: found 2 + 1 held (NEXT-D27D-BUGS.md). Clean: instrument expiry/settlement (not implemented at all: missing feature, not filed), options premium, InstrumentStatus, funding (#3096 still unfixed), two-venue backtests (only weak id-collision leads), multi-currency (Cache.ExchangeRate quote-to-quote, BNB fees close to #1844).
- Dec 27 wave 5: found 1 (NEXT-D27E-BUGS.md). Clean or filed: venue limits on order paths (grid target #3948, TWAP slices below MinNotional #2953), flag propagation (#3258, #2891, #3140, #228), Strategy API helpers (two-client unsubscribe #3075), liquidation multi-position (#2875), engine reconnect recovery (by design; subscription counted after refusal is #440/#4744 family). Lead: modify of a TWAP parent routed to the venue.
- Dec 27 wave 6 (10 helpers): found 3 + 1 held (NEXT-D27F-BUGS.md). Clean or filed: emulator/backtest trigger types (only 5 exist), time zones (engine is UTC only; emulated DAY stop #4340), determinism (#3093 price priority, #3953), command edge cases (#3363 duplicate submits, #4555, #668), order-book consumers (#4047, #3688, #3692, #3401), LiveClock vs TestClock (all match), look-ahead (clean apart from held bar replay). Weak: modify of another strategy's order not checked, cond.time.session 23:59 end inclusive, StopAsync cancels node timers before saving clock.
- Dec 27 wave 7 (10 helpers): found 4 (NEXT-D27G-BUGS.md). Clean or filed: contract multipliers (#5636 own, #3807), position flips (all observers clean), bracket partial entries (#79, #2539, #845), maker/taker fees (clean; #2137 pattern), quote-quantity orders (#3591 newgodev), multi-strategy start/stop (#3126 newgodev). Weak: run-once document whose own entry flips the position (near #2106), self-transition A to A is a no-op, two true condition transitions flip every frame.
- Dec 27 wave 8 (10 helpers): found 3 (NEXT-D27H-BUGS.md). Clean or filed: Core fix twins (NetExposure mark #3242/#3805, ReferencePrice #4008; all.tsv misses these), Backtest/paper twins (#5826, #3096), persistence round trips (TrimQuantity #2891), indicators vs textbook (clean), Bytex.Data catalog (#1504), CLI mapping (#4666 newgodev), results statistics (clean). Only one execution schedule exists (TwapSchedule). Weak: act.dca/act.ladder orders left working when phase ends, risk.exit ATR stop offset with no ATR.
- Dec 27 wave 9 (10 helpers): found 7 + 1 held (NEXT-D27I-BUGS.md). Clean or filed: venue event order (#3991 slx202 position events after fill), strategy stop paths (#4418, #1863, #4840, #3662, #4766). Instrument/market status is not read by any engine (missing feature). Weak: OrderPolicy cash check ignores fees; OCO caps count a just-filled sibling; risk.exit stopLevel missing at reprice; cond.not missing input reads true.
- Dec 27 wave 10 (10 helpers): found 2 (NEXT-D27J-BUGS.md), both close to existing issues (#4737, #2139). Clean or filed: cond.* missing inputs (#3557), Live fix twins (#3198, #3597; Live control/stop/restore twins worn out), OrderPolicy throttles (#5425, #2861), trailing stops (#3258; trailing can't be emulated), funding (clean), data.*/level.* (#3698 pattern), engine reuse after Reset (clean in 17 scenarios), Portfolio/Cache queries (#5638). Yield is falling: about 2 per 10 helpers.
- Dec 27 wave 11 (10 helpers): found 3 + 1 held (NEXT-D27K-BUGS.md). Clean or filed: fill models (#3996), derived data (none exists; #5638, #3401), message bus (clean), external claims (clean), list legs vs MaxPosition (#2893, #4474, #1282), GTD changes (modify can't change expiry; #4555, #3461, #4768, #5812), phase flip A<->B (#5349/#5350 newgodev). Weak: act.order cancelAfterBars stops counting when its phase is left; venue BookType setting never read.
- Dec 27 wave 12 (10 helpers): found 3 (NEXT-D27L-BUGS.md). Clean or filed: IOC/FOK on depth (#606, #1827, #4782 newgodev), routing bookkeeping (#2575 own, #3975), risk.exit trail/breakeven (#5464), reduce-only stacking (clean), act.bracket/ladder/grid (many filed), execution client base (#4555), strategy contingencies (#5656). Yield about 3 per 10 helpers.
- Jan 2: of the Dec 27 batches, everything through NEXT-D27K is posted (#5878-#5942). NEXT-D27L: 2 still unposted, rebased on 1.0.2 (sireadell-paper-checkpoint-start-retry, sireadell-held-trailing-release-basis); warmup-end-tied-live-bar fixed upstream in 1.0.2, dropped. Upstream main moved to 1.0.2 (109 commits after 0cc833d): rebase and re-test any older unposted branch before posting.
- Jan 2 round J2 (5 helpers on 1.0.2 changes in OrderPolicy, OrderCoordinator, backtest venue, Documents, Live/Indicators): 0 new. Filed: #6748 (OCO exit pair list reduction), #6577/#7009 (reversal exit sizing), #6460 (quote budget modify), #6480 (risk.exit Submitted cancel), #7361. Note: Sireadell's #5842 is only half fixed in 1.0.2 (netting case with no venue position id still gives 2 @ 105). Weak: paper venue after halt/restore waits for a full book image nobody requests.
- Jan 2 round J2b (10 helpers on 1.0.2 changes): found 2 (NEXT-J2-BUGS.md: sireadell-restored-market-hold, sireadell-history-live-bar-stamp; not posted). Filed or clean: #6513, #6632, #7073, #6606, #6960, #7001, #3557, #760, #6870, #2786; network Retry-After shared limiter is the rest of Sireadell's #5764 (comment, not new); #5762 mid-interval start is a comment on it.
