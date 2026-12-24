<#
.SYNOPSIS
  Installs or upgrades the machine widget for the current user. No admin rights needed.
.PARAMETER Uninstall
  Removes the program, its Start menu entry and its start-up entry. Settings stay in %LOCALAPPDATA%\MachineWidget.
#>
param([switch]$Uninstall)

$ErrorActionPreference = 'Stop'
$target   = Join-Path $env:LOCALAPPDATA 'Programs\MachineWidget'
$program  = Join-Path $target 'MachineWidget.exe'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Machine widget.lnk'
$runKey   = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Stop-Widget {
    $running = @(Get-Process MachineWidget -ErrorAction SilentlyContinue | Where-Object Path -eq $program)
    $running | Stop-Process -Force -Confirm:$false
    $running | Wait-Process -Timeout 10
}

if ($Uninstall) {
    Stop-Widget
    Remove-ItemProperty $runKey -Name MachineWidget -ErrorAction SilentlyContinue
    foreach ($item in $shortcut, $target) { if (Test-Path $item) { Remove-Item $item -Recurse -Force -Confirm:$false } }
    'Removed. If Claude Code uses the widget as its status line, also delete "statusLine" from ~/.claude/settings.json.'
    return
}

$project = Join-Path $PSScriptRoot '..\src\MachineWidget.App'
$build   = Join-Path ([IO.Path]::GetTempPath()) "MachineWidget-$([guid]::NewGuid())"
try {
    dotnet publish $project -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true -p:DebugType=none -o $build --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'The build failed. The installed version was not touched.' }

    $isUpgrade = Test-Path $program
    Stop-Widget
    # Claude Code may be running the status line at this moment, so locked files are tried again.
    robocopy $build $target /MIR /R:10 /W:1 /NJH /NJS /NDL /NFL /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copying to $target failed (robocopy $LASTEXITCODE)." }
}
finally {
    if (Test-Path $build) { Remove-Item $build -Recurse -Force -Confirm:$false }
}

$link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
$link.TargetPath = $program
$link.Save()

# An upgrade keeps whatever was chosen in the widget's settings.
if (-not $isUpgrade) { Set-ItemProperty $runKey -Name MachineWidget -Value "`"$program`"" }

Start-Process $program
"Installed to $target"
exit 0
