# Runs the Bybit sandbox node for the hackathon entry and keeps everything a reviewer needs.
# Start it from the root of the bytex clone, on branch sireadell-sandbox-bybit, in its own PowerShell window:
#   powershell -ExecutionPolicy Bypass -File C:\bytex-runs\run-bybit-sandbox.ps1 -Duration 03:00:00
# Output goes to C:\bytex-runs\bybit\ (outside the repository, so nothing from the run can be committed by accident).
param(
    [string]$Duration = '03:00:00',
    [string]$OutDir = 'C:\bytex-runs\bybit'
)
$ErrorActionPreference = 'Stop'
$repo = (git rev-parse --show-toplevel).Trim()
Set-Location $repo
New-Item -ItemType Directory -Force $OutDir | Out-Null
$log = Join-Path $OutDir 'bybit-run.log'
$err = Join-Path $OutDir 'bybit-run.err'
$meta = Join-Path $OutDir 'bybit-meta.txt'
if (Test-Path $log) { throw "$log already exists: move it away first, so two runs never mix." }

$utc = { (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ss.fffZ') }
@(
    "start_utc=$(& $utc)",
    "branch=$((git rev-parse --abbrev-ref HEAD).Trim())",
    "commit=$((git rev-parse HEAD).Trim())",
    "base=$((git rev-parse HEAD~1).Trim())",
    "sdk=$((dotnet --version).Trim())",
    "os=$([Environment]::OSVersion.VersionString) $([Environment]::Is64BitOperatingSystem)",
    "duration=$Duration",
    "command=dotnet run --project src/Bytex.Cli -- --plugins ./plugins run --config examples/configs/sandbox-bybit-ema-cross.json --duration $Duration"
) | Set-Content -Encoding ascii $meta

$argsList = @('run', '--project', 'src/Bytex.Cli', '--', '--plugins', './plugins', 'run',
              '--config', 'examples/configs/sandbox-bybit-ema-cross.json', '--duration', $Duration)
$p = Start-Process -FilePath 'dotnet' -ArgumentList $argsList -RedirectStandardOutput $log -RedirectStandardError $err -NoNewWindow -PassThru
$null = $p.Handle   # keeps the exit code readable after the process ends
Write-Host "Node started at $(& $utc). Log: $log. Leave this window open; the node stops by itself after $Duration."
while (-not $p.HasExited) {
    Start-Sleep -Seconds 60
    if (Test-Path $log) {
        $last = Get-Content $log -Tail 1
        Write-Host ("[{0}] {1}" -f (Get-Date).ToUniversalTime().ToString('HH:mm:ss'), $last)
    }
}
$p.WaitForExit()
"exit_code=$($p.ExitCode)" | Add-Content -Encoding ascii $meta
"end_utc=$(& $utc)" | Add-Content -Encoding ascii $meta
Write-Host "Node exited with code $($p.ExitCode) at $(& $utc)."
Get-Content $meta
