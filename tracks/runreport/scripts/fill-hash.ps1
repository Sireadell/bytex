# SHA-256 of the OrderFilled lines of a backtest-ema-cross log, computed the same way as
#   grep -F 'OrderFilled(' run.log | sha256sum
# on Linux or macOS: each matching line, LF-terminated, UTF-8. The file's own encoding (UTF-8 or the UTF-16
# that Windows PowerShell 5.1 writes) and CRLF line ends do not change the result.
# Usage: powershell -ExecutionPolicy Bypass -File fill-hash.ps1 -Log <ema-run.log>
param([Parameter(Mandatory = $true)][string]$Log)

$lines = @(Select-String -LiteralPath $Log -SimpleMatch 'OrderFilled(' | ForEach-Object { $_.Line.TrimEnd("`r") })
$text = ($lines -join "`n") + "`n"
$sha = [System.Security.Cryptography.SHA256]::Create()
$hash = ($sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($text)) | ForEach-Object { $_.ToString('x2') }) -join ''
"$($lines.Count) OrderFilled lines, sha256 $hash"
