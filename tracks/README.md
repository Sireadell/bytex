# Track upgrades (Dec 23, 2026)

Each folder has BENCHMARK.md (rivals, rubric, the bar), ENTRY.md (PR or issue text to post) and PC-STEPS.md (what must run on the PC).

All code is already on the fork (github.com/Sireadell/bytex). Where a PC-STEPS.md says to apply a patch or bundle, use these branches instead:

| Track | Fork branch | How it goes out |
| --- | --- | --- |
| Strategy, new entry | `sireadell-drawdown-floor` (bb1dda6, on main 0cc833d) | push the PR first, then run the real-data check in strategy/PC-STEPS.md and add its result |
| Strategy, #387 | `sireadell-round-number-bid-v2` (3cac873) | `git push fork sireadell-round-number-bid-v2:sireadell-round-number-bid` (fast-forward), then paste the new body |
| Strategy, #388 | `sireadell-quiet-market-grid-v2` (ca458a4) | `git push fork sireadell-quiet-market-grid-v2:sireadell-quiet-market-grid` (fast-forward), then paste the new body |
| Indicator, #3229 | `indicator-choppiness-v2` (2a43951) | `git push fork indicator-choppiness-v2:indicator-choppiness` (fast-forward), then paste the new body |
| Sandbox, Bybit | `sireadell-sandbox-bybit` (a48203d, on main 0cc833d) | live run first (sandbox/PC-STEPS.md), then new PR |
| Run report, #389 | none (issue body) | PC run (runreport/PC-STEPS.md), then edit #389 |

The sandbox choice is Bybit, not OKX (see sandbox/BENCHMARK.md). Only a person's first sandbox PR counts, so do not open the OKX one.
