# Exchange sandbox track: benchmark (surveyed 23 Dec 2026, ~14:00 UTC)

## Decision: Bybit

Sireadell has no sandbox PR yet, so the first one posted is the claim and cannot be changed.
Of the six exchanges, **Bybit has the weakest field**: 11 entries, the best of them a 14-minute
excerpt with one fill, and 9 of the 11 leave out the documentation line, so the repository's own
`ShippedArtifactsTests` fails on their branches. OKX and Bitget already have 3- to 4.5-hour logs
with fills checked against the venue's own candles; Sireadell cannot be "clearly the strongest" there.
The prepared OKX branch (`sireadell-sandbox-okx`, never run live) is therefore **not** used.

## Published criteria (from the repo, verbatim where it matters)

- Issue file `sandbox-bybit.md`: the config as specified (steps 1-3), then "Include a short log from the
  run showing the market, Sandbox execution and evidence that the node received public market data.
  A positive data count in a node heartbeat, a live quote or candle, or a simulated fill consistent
  with the live feed can show this. A timestamped price and a fill are both optional.
  **A more complete log helps the judges compare runs.**"
- "The strongest accepted configuration for each exchange gets its paid place, and on a tie the earlier one."
  One exchange per person; the first sandbox PR is the claim.
- `.github/hackathon/README.md`: `shortlisted` = passed the technical check; `bounty-accepted` after the
  6 Jan 2027 23:59 UTC deadline; submissions can be updated until then; CI is not required.
- PR template: What and why / Tests / Checklist.

## Field (sandbox PRs found by search, 23 Dec)

| Exchange | Open entries | Shortlisted | Best rival (date) | Best rival's run | Verdict |
|---|---:|---:|---|---|---|
| OKX | 18 (+1 closed) | 4 | #3383 (22 Dec), #3394, #3777 | 3 h, 179 heartbeats, 18 fills, every fill checked against OKX candles, clock and reconnect analysis | Out of reach |
| Bitget | 11 (+1 closed) | 9 | #3248 (21 Dec, shortlisted), #3720 | 59 + 75 + 75 min runs, 5 round trips, candle check, deliberate feed-cut test; #3720 90 min + 3 h logs | Out of reach |
| Kraken | 14 | 9 | #3432 (22 Dec), #2368, #2757 | 55 min, 3 fills, new offline test, docs | Strong |
| Gate | 12 | 6 | #3536 (22 Dec), #455 | 30 min, 29 heartbeats, 4 orders, docs | Medium |
| Hyperliquid | 14 | 6 | #3539 (22 Dec), #3534 | 18 min, 17 heartbeats, **no fills**, docs | Weak |
| **Bybit** | **11** | **7** | **#188 (14 Dec, SL), #2209 (17 Dec, SL), #3273 (22 Dec, SL)** | **#188: 60 s + 15 s stop check; #2209: 14 min excerpt, 1 fill, no stop; #3273: 16 min excerpt, 0 fills** | **Weakest** |

Hyperliquid is the only close alternative. Bybit was preferred because its best rival is still no
better than Hyperliquid's, a spot cash account is simpler to check line by line than a perpetual margin
account (funding handling in the paper venue is the subject of open bug reports, among them Sireadell's
own #3097, so a perpetual run on `main` is more likely to show something odd), and two thirds of
Bybit's entries fail the repo's own test.

Every Bybit config is semantically identical to the one the issue specifies (checked by normalised JSON
diff of all 11): the config cannot separate entries. Only the documentation line, the log and the
analysis can.

### Bybit rivals in detail

| PR | Author | Opened (UTC) | SL | Docs line (test green) | Log | Heartbeats | Fills | Clean stop |
|---|---|---|---|---|---|---:|---:|---|
| #117 | xiaxuebin-Ben | 14 Dec 03:03 | yes | no (fails) | none | 0 | 0 | no |
| #188 | killdabeat91 | 14 Dec 05:52 | yes | yes | 60 s + 15 s `--duration` stop | 1 | 0 | yes |
| #811 | Bangbee13 | 15 Dec 11:42 | yes | no (fails) | a few lines | 0 | 0 | no |
| #1300 | boowenchen | 16 Dec 00:18 | yes | yes | 60 s, Debug level | 1 | 0 | no |
| #1707 | dextermos-dev | 16 Dec 09:03 | no | no (fails) | startup only | 0 | 0 | no |
| #2209 | defawang299-cmd | 17 Dec 07:21 | yes | no (fails) | 14 min, heartbeats thinned | 5 | 1 (buy) | no |
| #2653 | IronCodeTrade | 20 Dec 00:55 | no | no (fails) | startup only | 0 | 0 | no |
| #2859 | luluhsiao99 | 21 Dec 03:00 | yes | no (fails) | 2.5 min + control-channel prices | 1 | 0 | no |
| #3273 | xoqoniy | 22 Dec 01:50 | yes | no (fails) | 16 min excerpt, one reconnect | 2 | 0 | no |
| #3418 | abangdwie | 22 Dec 12:36 | no | no (fails) | a few lines | 0 | 0 | no |
| #3743 | kentsmallt | 23 Dec 10:00 | no | no (fails) | 1 min | 1 | 0 | no |

"Fails" = I reproduced it: with the Bybit config and no docs line,
`ShippedArtifactsTests.Every_example_configuration_is_named_by_the_documentation_that_walks_through_it`
fails ("Not found: sandbox-bybit-ema-cross.json").

### What the strongest entries anywhere in the track do (learned, not copied)

- #3383 (OKX): `--duration 03:00:00`, self-stop with exit 0, all 16 orders checked against OKX's own
  1-minute range, EMA signals rebuilt from OKX candles, clock offset measured, reconnects explained,
  final balances reconciled to 8 decimals, complete log at the end, honest "says nothing about profit".
- #3248 (Bitget): two independent runs, a fills table with the venue's candle low-high per minute,
  round-trip P&L with fees, a deliberate feed-cut test, full logs in `<details>`.
- #3777 / #3720: complete, unedited log; one-line summary of heartbeats, data count, errors, stop.
- #2859: live prices read through the documented control channel.

## Rubric (100 points), derived from the published criteria

| # | Criterion | Points | How scored |
|---|---|---:|---|
| A | Config exactly as the issue specifies | 15 | all fields; no extras |
| B | Repo checks pass with it (docs line, ShippedExample/ShippedArtifacts) | 10 | 10 if the docs test passes, 0 if it fails |
| C | Log shows market, Sandbox execution and public data (the stated minimum) | 15 | 5 each |
| D | Completeness and length of the log ("a more complete log helps") | 20 | unthinned log; <5 min 3, 5-20 min 8, 20-60 min 12, 1-2 h 16, 3 h+ 20; minus 2 if thinned or excerpted |
| E | Simulated fills consistent with the live feed | 15 | fills 5, complete round trips 5, fills checked against the venue's own data 5 |
| F | Clean stop (and exit code) shown | 5 | |
| G | Analysis and reproducibility | 20 | summary table, heartbeat table, requirement-by-requirement check, account reconciliation, EMA rebuild, environment and exact commands, honest limits |

## Scores

| Entry | A | B | C | D | E | F | G | Total |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| #188 Bybit (best Bybit rival on this rubric) | 15 | 10 | 15 | 3 | 0 | 5 | 6 | **54** |
| #2209 Bybit | 15 | 0 | 15 | 6 | 5 | 0 | 4 | **45** |
| #3273 Bybit | 15 | 0 | 15 | 6 | 0 | 0 | 5 | **41** |
| #1300 Bybit | 15 | 10 | 15 | 3 | 0 | 0 | 4 | **47** |
| #3539 Hyperliquid (for comparison) | 15 | 10 | 15 | 8 | 0 | 5 | 6 | 59 |
| #3383 OKX (top of the whole track) | 15 | 10 | 15 | 20 | 15 | 5 | 19 | 99 |
| Sireadell before (OKX branch, no run, no log) | 15 | 10 | 0 | 0 | 0 | 0 | 0 | **25** |
| Sireadell after, branch only (config + docs, run not yet done) | 15 | 10 | 0 | 0 | 0 | 0 | 0 | 25 |
| **Sireadell after the PC run per PC-STEPS.md (target)** | 15 | 10 | 15 | 20 | 15 | 5 | 18-20 | **98-100** |

The "after" score depends entirely on the run on Sireadell's PC; nothing has been run against Bybit yet.

## The bar (what Sireadell's Bybit entry must have)

1. The config exactly as the issue says (done: `examples/configs/sandbox-bybit-ema-cross.json`, identical to the
   spec by normalised diff) **and** the docs line (done: `docs/integrations/bybit.md` "Paper trading"), so the
   repo's own `ShippedArtifactsTests` passes, which 9 of 11 rivals do not.
2. A live run of **at least 2 h, target 3 h** with the issue's command plus `--duration 03:00:00`: about 180
   one-minute heartbeats, every one with a rising data count (rivals: at most 5).
3. **Several simulated fills and complete round trips** (rivals: at most one buy, never a sell).
4. **Every fill checked against Bybit's own public 1-minute candles** (low-high of that minute) and the EMA 5/13
   orders rebuilt from those candles (no Bybit rival does either).
5. **Clean self-stop, exit code 0**, `Trading node SANDBOX-001 stopped` in the log, no `fail` lines.
6. **The complete, unthinned log** in the PR (body `<details>`, or committed as a .txt if it is too long), plus a
   summary table, a heartbeat table every 15 minutes, a requirement-by-requirement table quoting the log line that
   meets each, the simulated account reconciled from the fills, and any reconnects listed.
7. Environment and exact commands (Windows, SDK version, commit, UTC start and end, clock offset), and honest
   limits (no claim about profit; nothing sent to Bybit).
8. **Post as soon as the run is checked.** The OKX and Bitget fields went from thin to 3-hour logs in two days;
   the same can happen on Bybit, and a later entry only wins if it is clearly stronger.

## Risks

- Bybit's public endpoints must be reachable from Sireadell's PC (api.bybit.com for instruments, stream.bybit.com
  for data). PC-STEPS step 0 checks this before the long run. If Bybit is unreachable, do not post anything:
  come back for a Hyperliquid entry instead (the claim is only made by posting).
- A quiet market can give few crossovers in 3 h; EMA 5/13 on 1-minute bars has crossed several times per hour
  in every rival run seen, so this is unlikely. If the run has fewer than 2 round trips, run again (PC-STEPS).
- Body size: GitHub caps a PR body at 65,536 characters. The report tool trims only heartbeat lines, and says so,
  if the complete log does not fit; the complete log then goes in as a committed .txt.
