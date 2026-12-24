# Machine widget

A small always-on Windows widget: CPU, memory, GPU and heat, which apps are using them, and whether Claude Code needs you.
It runs entirely on this PC. It makes no network requests, needs no admin rights and installs no driver.

## Install, upgrade, remove

Needs the .NET 10 SDK.

```powershell
powershell -ExecutionPolicy Bypass -File scripts\install.ps1             # install or upgrade
powershell -ExecutionPolicy Bypass -File scripts\install.ps1 -Uninstall  # remove
```

It starts with Windows (Settings tab) and is in the Start menu. **Ctrl + Alt + M** shows or hides it.

## The pill

Shrunk to a pill, the widget moves to the next corner when the mouse reaches it, so you can get at what is underneath.
Hold **Ctrl** to make it stay, then click it to open the card or drag it somewhere else.

## Claude Code

Working, waiting and finished come from Claude Code's own session files. Cost, context and the 5-hour limit come from its
status line, which needs this in `~/.claude/settings.json`:

```json
"statusLine": { "type": "command", "command": "C:/Users/<you>/AppData/Local/Programs/MachineWidget/MachineWidget.exe --statusline" }
```

The widget's pop-ups replace Claude Code's own `Notification` and `Stop` hooks. If you removed those and uninstall the widget,
put them back.

## Ending apps

"End it" asks the app to close, as its X button does. If it stays open, usually to ask about unsaved work, the widget leaves it
alone and offers "End anyway".

## Heat

Windows gives CPU core temperature only to admin drivers, so the Heat tile shows the graphics chip, and "Too hot" compares it with
the temperature at which that chip slows itself down. "System" is a slower sensor elsewhere in the PC.

## Code

| Folder | Holds |
|---|---|
| `src/MachineWidget.Core` | Rules only: samples, history, alerts, health wording. No Windows calls. |
| `src/MachineWidget.Platform` | One reader per source: processes, counters, temperature, battery, health, Claude Code, ports. |
| `src/MachineWidget.App` | The WPF window, tray icon, pop-ups and settings. |
| `design/index.html` | The approved mockup. |

```powershell
dotnet test                                                     # also draws the views to the test output's snapshots folder
powershell -ExecutionPolicy Bypass -File scripts\measure.ps1    # checks memory and CPU of the installed widget
```
