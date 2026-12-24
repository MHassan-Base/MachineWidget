<#
.SYNOPSIS
  Checks the running widget against its budget: at most 120 MB of private memory and 1% of the whole CPU, over 30 seconds.
#>
$ErrorActionPreference = 'Stop'
$seconds = 30; $memoryBudget = 120; $cpuBudget = 1.0

$widget = @(Get-Process MachineWidget -ErrorAction SilentlyContinue | Where-Object { $_.MainModule.FileName -like "$env:LOCALAPPDATA\Programs\*" })
if ($widget.Count -ne 1) { throw 'Start the installed widget first.' }
$widget = $widget[0]

$before = $widget.TotalProcessorTime
$clock  = [Diagnostics.Stopwatch]::StartNew()
Start-Sleep -Seconds $seconds
$widget.Refresh()
$cpu    = ($widget.TotalProcessorTime - $before).TotalSeconds / $clock.Elapsed.TotalSeconds / [Environment]::ProcessorCount * 100
$memory = (Get-CimInstance Win32_PerfFormattedData_PerfProc_Process -Filter "IDProcess=$($widget.Id)").WorkingSetPrivate / 1MB

'CPU {0:0.00}% of {1}%, memory {2:0} of {3} MB' -f $cpu, $cpuBudget, $memory, $memoryBudget
if ($cpu -gt $cpuBudget -or $memory -gt $memoryBudget) { 'Over budget.'; exit 1 }
'Within budget.'
