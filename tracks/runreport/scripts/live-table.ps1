# Turns a dotnet test TRX file from the live venue check into the Markdown tables used in the run report.
# Works in Windows PowerShell 5.1 and PowerShell 7. Reads only the TRX file; changes nothing.
# Usage: powershell -ExecutionPolicy Bypass -File live-table.ps1 -Trx <path-to.trx>
param([Parameter(Mandatory = $true)][string]$Trx)

[xml]$x = Get-Content -Raw -LiteralPath $Trx
$rows = @()
foreach ($r in $x.TestRun.Results.UnitTestResult) {
    $name = [string]$r.testName
    $family = ''
    if ($name -match 'family: "([a-z0-9-]+)"') { $family = $Matches[1] }
    $err = ''
    if ($r.outcome -ne 'Passed' -and $r.Output -and $r.Output.ErrorInfo) {
        $err = ([string]$r.Output.ErrorInfo.Message) -replace '\s+', ' '
        $err = $err.Trim()
        if ($err.Length -gt 200) { $err = $err.Substring(0, 200) }
        $err = $err.Replace('|', '\|')
    }
    $rows += [pscustomobject]@{
        Live    = $name.StartsWith('Bytex.Adapters.Tests.Live.')
        Family  = $family
        Venue   = ($family -split '-')[0].ToUpperInvariant()
        Outcome = [string]$r.outcome
        Seconds = [TimeSpan]::Parse([string]$r.duration).TotalSeconds
        Error   = $err
    }
}

$live = @($rows | Where-Object { $_.Live })
$other = @($rows | Where-Object { -not $_.Live })
$lp = @($live | Where-Object { $_.Outcome -eq 'Passed' }).Count
$lf = @($live | Where-Object { $_.Outcome -eq 'Failed' }).Count
$ln = $live.Count - $lp - $lf
$op = @($other | Where-Object { $_.Outcome -eq 'Passed' }).Count
$of = @($other | Where-Object { $_.Outcome -eq 'Failed' }).Count

"Selected $($rows.Count) tests: $($live.Count) live venue checks (Bytex.Adapters.Tests.Live.*), $($other.Count) other tests matched by the filter."
"Live: $lp passed, $lf failed, $ln not run. Other: $op passed, $of failed."
"TRX run window: $($x.TestRun.Times.start) -> $($x.TestRun.Times.finish)"
''
'| Venue | Family | Checks | Passed | Failed | Slowest | First error |'
'|---|---|---:|---:|---:|---:|---|'
foreach ($g in ($live | Group-Object Family | Sort-Object Name)) {
    $items = @($g.Group)
    $p = @($items | Where-Object { $_.Outcome -eq 'Passed' }).Count
    $f = @($items | Where-Object { $_.Outcome -eq 'Failed' }).Count
    $slow = ($items | Measure-Object Seconds -Maximum).Maximum
    $first = @($items | Where-Object { $_.Outcome -ne 'Passed' } | Select-Object -First 1)
    $e = ''
    if ($first.Count -gt 0) { $e = $first[0].Error }
    '| {0} | {1} | {2} | {3} | {4} | {5:N1} s | {6} |' -f $items[0].Venue, $g.Name, $items.Count, $p, $f, $slow, $e
}
''
'| Venue | Checks | Passed | Failed | Time in checks |'
'|---|---:|---:|---:|---:|'
foreach ($g in ($live | Group-Object Venue | Sort-Object Name)) {
    $items = @($g.Group)
    $p = @($items | Where-Object { $_.Outcome -eq 'Passed' }).Count
    $f = @($items | Where-Object { $_.Outcome -eq 'Failed' }).Count
    $sum = ($items | Measure-Object Seconds -Sum).Sum
    '| {0} | {1} | {2} | {3} | {4:N1} s |' -f $g.Name, $items.Count, $p, $f, $sum
}
