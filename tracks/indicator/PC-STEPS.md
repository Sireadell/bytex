# PC steps: push the CHOP upgrade to PR #3229

No live exchange data is needed for this track. The only step that has to run on Sireadell's PC is the push, plus pasting the PR body. Everything below is plain git on Windows PowerShell with the .NET 10 SDK.

Files to copy from this folder to the PC (for example into `C:\bytex-chop\`):
- `indicator-choppiness.bundle` (sha256 `9ea72c8f498343949908d3f254b31f74c154a4e680625e2c723ac9f6390ba054`), or the two files in `patches\`
- `ENTRY.md` (the PR body)

## 1. Get the branch

```powershell
# In the existing clone of github.com/Sireadell/bytex (or clone it fresh):
git clone https://github.com/Sireadell/bytex.git C:\src\bytex   # skip if you already have it
cd C:\src\bytex
git fetch origin indicator-choppiness
git switch indicator-choppiness          # or: git switch -c indicator-choppiness origin/indicator-choppiness
git log --oneline -1                     # must show 26d759a Add Choppiness Index indicator (CHOP)

(Get-FileHash C:\bytex-chop\indicator-choppiness.bundle -Algorithm SHA256).Hash   # must match the sha256 above
git bundle verify C:\bytex-chop\indicator-choppiness.bundle
git pull --ff-only C:\bytex-chop\indicator-choppiness.bundle indicator-choppiness
git log --oneline -3
```

Expected:
```
2a43951 Test CHOP against independent references
ccb9051 Take CHOP's logarithms in decimal and document readings above 100
26d759a Add Choppiness Index indicator (CHOP)
```

If the bundle can't be used, apply the patches instead. The hashes will then differ, but the content is the same:
```powershell
git am C:\bytex-chop\patches\0001-*.patch C:\bytex-chop\patches\0002-*.patch
```

## 2. Check before pushing (about 2 minutes)

```powershell
dotnet test tests/Bytex.Indicators.Tests/Bytex.Indicators.Tests.csproj -m:1
dotnet test tests/Bytex.Cli.Tests/Bytex.Cli.Tests.csproj -m:1 --filter "FullyQualifiedName~PublicSurfaceTests"
```

Must show `Passed! - Failed: 0, Passed: 547` and `Passed! - Failed: 0, Passed: 22`. This run on Windows is also the cross-platform check: the decimal logarithm should give the same digits as on Linux, where it was run here.

## 3. Push and update the PR (needs Sireadell's yes: it is a public change under their name)

```powershell
git push origin indicator-choppiness     # plain fast-forward from 26d759a; no --force
```

Then open https://github.com/BYTEX-TRADE/bytex/pull/3229, choose Edit on the description, and paste the markdown block from `ENTRY.md` (everything between the outer ```markdown fences) over the old body. Keep the title `Add Choppiness Index indicator (CHOP)`.

Do not open a new PR. The first PR is the claim for the indicator.
