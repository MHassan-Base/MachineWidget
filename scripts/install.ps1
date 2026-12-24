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
$fresh    = "$target.new"
$previous = "$target.old"
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Machine widget.lnk'
$runKey   = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

function Stop-Widget {
    $running = @(Get-Process MachineWidget -ErrorAction SilentlyContinue | Where-Object Path -eq $program)
    $running | Stop-Process -Force -Confirm:$false
    $running | Wait-Process -Timeout 10
}

function Remove-Folder([string]$path) {
    if (Test-Path $path) { Remove-Item $path -Recurse -Force -Confirm:$false }
}

# Claude Code may be running the status line at this moment, which locks the folder, so a failed move is tried again.
function Move-Folder([string]$from, [string]$to) {
    for ($attempt = 1; ; $attempt++) {
        try { [IO.Directory]::Move($from, $to); return }
        catch { if ($attempt -eq 40) { throw }; Start-Sleep -Milliseconds 250 }
    }
}

if ($Uninstall) {
    Stop-Widget
    Remove-ItemProperty $runKey -Name MachineWidget -ErrorAction SilentlyContinue
    if (Test-Path $shortcut) { Remove-Item $shortcut -Confirm:$false }
    Remove-Folder $target
    'Removed. Two things in ~/.claude/settings.json are yours to change back, if you use Claude Code with the widget:'
    '  - delete "statusLine"'
    '  - put back the "Notification" and "Stop" hooks for Claude''s own pop-ups; a copy is in settings.json.before-machinewidget'
    return
}

# An earlier run that was cut off between the two moves left the working version aside.
if ((Test-Path $previous) -and -not (Test-Path $target)) { Move-Folder $previous $target }
Remove-Folder $previous
Remove-Folder $fresh

try {
    $project = Join-Path $PSScriptRoot '..\src\MachineWidget.App'
    dotnet publish $project -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true -p:DebugType=none -o $fresh --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'The build failed. The installed version was not touched.' }

    $isUpgrade = Test-Path $program
    Stop-Widget
    try {
        if (Test-Path $target) { Move-Folder $target $previous }
        Move-Folder $fresh $target
    }
    catch {
        if ((Test-Path $previous) -and -not (Test-Path $target)) { Move-Folder $previous $target }
        throw
    }
    finally {
        if (Test-Path $program) { Start-Process $program }
    }
}
finally {
    Remove-Folder $fresh
}
Remove-Folder $previous

$link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
$link.TargetPath = $program
$link.Save()

# An upgrade keeps whatever was chosen in the widget's settings.
if (-not $isUpgrade) { Set-ItemProperty $runKey -Name MachineWidget -Value "`"$program`"" }

"Installed to $target"
exit 0
