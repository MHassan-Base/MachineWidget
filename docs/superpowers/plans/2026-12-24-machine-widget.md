# Machine Widget Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn the approved mockup into a real always-on Windows widget that runs entirely on this PC.

**Architecture:** One WPF process. `Core` holds pure rules (samples, history, alerts, formatting) and has no Windows calls. `Platform` holds one reader per data source behind small interfaces. `App` is the view. A one-second sampler on a background thread produces an immutable `Sample`; the view only renders it. WPF was chosen over WebView2 because a browser engine would make the widget itself a large memory user on a 15.3 GB PC; the cost is re-creating the mockup's CSS in XAML.

**Tech Stack:** C# / .NET 10, WPF, WinForms `NotifyIcon`, xUnit. No other runtime packages except `System.Management`.

**Spec:** `design/index.html` (approved mockup), plus the decisions below.

## Global Constraints

- Local only: no network calls, no telemetry, no server.
- Never runs elevated and installs no driver or service.
- Idle budget: private working set at most 120 MB, CPU at most 1% of the whole machine, averaged over 30 s with the card showing.
- Sizes from the mockup: card 360 px, side panel 440 px, header 98 px, tile 112 px, row 40 px, card radius 18 px.
- Colours, copy and alert order come verbatim from the mockup. Light and dark follow Windows.
- History is 121 samples, 30 s apart, with the last one live.
- A reading with no source shows `–`; never a made-up number.

## Decisions the mockup does not settle

| Reading | Source (all checked on this PC without admin unless noted) |
|---|---|
| Per-app CPU, memory, disk activity | `NtQuerySystemInformation(SystemProcessInformation)`, one call for every process |
| Total memory | `GlobalMemoryStatusEx` |
| Total and per-app GPU | PDH `\GPU Engine(*)\Utilization Percentage` |
| Total disk | PDH `\PhysicalDisk(_Total)\Disk Bytes/sec` |
| GPU heat | `D3DKMTQueryAdapterInfo` type 62, hottest adapter |
| System heat | PDH `\Thermal Zone Information(*)\High Precision Temperature`, hottest zone |
| GPU slowdown point | `nvidia-smi -q -d TEMPERATURE` once at startup: current + T.Limit − slowdown T.Limit (77° here); none means no heat alert |
| Battery charge, time, power | `root/wmi BatteryStatus`; discharge rate is only meaningful off mains |
| Battery wear | `powercfg /batteryreport /xml` (`BatteryStaticData` fails here), at most daily |
| Storage, crashes, protection, updates | `Get-PhysicalDisk`'s WMI class, WER event 1001, `SecurityCenter2`, hotfix list and `RebootRequired` key; every 10 min |
| Claude sessions | `~/.claude/sessions/*.json` (`pid`, `cwd`, `name`, `status`, `statusUpdatedAt`); undocumented, so one reader only |
| Claude cost, context, 5-hour limit | `statusLine` stdin: `cost.total_cost_usd`, `context_window.used_percentage`, `rate_limits.five_hour.used_percentage` |
| Dev servers | `GetExtendedTcpTable` listeners whose process is a known dev runtime |

- **Heat (user decision: no admin).** The tile shows the GPU. Rows are `GPU`, `System`, `Slows down at`, `Power use`. "Too hot" compares GPU heat with its slowdown point using the mockup's spacing: urgent +2°, normal 0°, early −10°. Its text is `GPU is N° and slowing down`.
- **Plugged in.** Subtitle is `Battery N%, plugged in`; the battery alert never fires; `Power use` shows `Plugged in`.
- **Claude alerts (user decision: widget takes over).** The `Stop` and `Notification` entries are removed only after Task 7's live check. `notify.ps1` stays.
- **Status line (user decision: yes).** `MachineWidget.exe --statusline` stores the JSON under `%LOCALAPPDATA%\MachineWidget\claude\` and prints one short line, without loading WPF.
- **Not built:** situation buttons, fake desktop, fake terminal, simulated data, and `Restart this PC` (a mockup demo that would be destructive for real).

## Review Focus

- Session or settings file half-written or corrupt: keep the last good value or defaults, never crash.
- A process id reused between "End?" and "End it": the new process must not be killed.
- An app that refuses to end (Norton, elevated apps): say so on the row and stay responsive.
- Saved position on a monitor that is now unplugged: the widget appears on a visible screen.
- Sleep and resume: no huge CPU or disk spike in the first sample afterwards.

---

### Task 1: Rules (`Core`)

**Files:** Create `MachineWidget.slnx`, `.gitignore`, `src/MachineWidget.Core/{Sample,History,Alerts,Format}.cs`, `tests/MachineWidget.Tests/{HistoryTests,AlertsTests,FormatTests}.cs`

**Interfaces — Produces:**
- `enum Metric { Cpu, Memory, Gpu, Heat, Disk }`, `enum Tone { Calm, Done, Warn, Bad }`, `enum AlertLevel { Urgent, Normal, Early }`
- `record AppUse(string Id, string Name, bool CanEnd, double Cpu, double MemoryGb, double Gpu, double DiskMb)`
- `record Heat(double? Gpu, double? System, double? GpuLimit)`, `record Battery(double Charge, bool PluggedIn, double Watts, TimeSpan? Left)`
- `record Sample(DateTimeOffset At, double Cpu, double MemoryGb, double MemoryTotalGb, double Gpu, double DiskMb, Heat Heat, Battery? Battery, IReadOnlyList<AppUse> Apps)`
- `enum SessionState { Idle, Working, Asking, Finished }`, `record ClaudeSession(string Id, int Pid, string Name, SessionState State, DateTimeOffset Since)`
- `History.Add(Sample)`, `History.Samples`; `Alerts.Evaluate(Sample, IReadOnlyList<ClaudeSession>, AlertLevel) -> IReadOnlyList<Alert>`
- `record Alert(string Kind, Tone Tone, string Title, string Text, AlertAction? Action)`, `record AlertAction(string Label, ActionKind Kind, string Target)`

- [ ] **Step 1: Write failing tests** for: order `ask, heat, batt, mem, done, cpu`; each threshold at, and just below, its value for all three levels (memory 95/85/75, CPU 99/80/60, battery 10/20/30); no battery alert when plugged in or absent; no heat alert when GPU heat is null; no End action when `CanEnd` is false; history replaces the live sample within 30 s and caps at 121; formats `2.1%`, `80%`, `600 MB`, `3.4 GB`, `3 h 5 min`, `–`.
- [ ] **Step 2:** `dotnet test` fails to compile. **Step 3:** Implement. **Step 4:** `dotnet test` passes. **Step 5:** Commit.

### Task 2: Live readings (`Platform`)

**Files:** Create `src/MachineWidget.Platform/{ProcessReader,PdhReader,GpuHeatReader,BatteryReader,AppCatalog,Sampler}.cs`, `tests/MachineWidget.Tests/{AppCatalogTests,SamplerTests,LiveReadingTests}.cs`

**Interfaces — Produces:** `ProcessReader.Read() -> IReadOnlyList<ProcessUse>` where `ProcessUse(int Pid, long Started, string ImageName, TimeSpan Cpu, long PrivateBytes, long IoBytes)`; `AppCatalog.Resolve(ProcessUse) -> AppIdentity(string Id, string Name, bool CanEnd)`; `Sampler.Next() -> Sample`; `Sampler.ProcessesOf(string appId) -> IReadOnlyList<ProcessUse>`

- [ ] **Step 1: Write failing tests** for: `claude.exe` is `Claude Code`; anything under the Windows folder is `Windows` with `CanEnd` false; the widget itself cannot be ended; other apps use their file description, else the image name; a gap over 5 s between samples yields zero rates; a reused pid is a new process. Live test: total memory is 15–16 GB, CPU is 0–100, GPU heat is null or 10–110.
- [ ] **Step 2:** Confirm failure. **Step 3:** Implement; probe the two unprobed sources first and correct the table if either fails. **Step 4:** Tests pass. **Step 5:** Commit.

### Task 3: The card, pill, tray and theme (`App`)

**Files:** Create `src/MachineWidget.App/{Program.cs,App.xaml,WidgetWindow.xaml,WidgetViewModel.cs,TrayIcon.cs,Placement.cs}`, `Themes/{Light,Dark,Controls}.xaml`, `tests/MachineWidget.Tests/{ViewModelTests,PlacementTests}.cs`

**Interfaces — Produces:** `WidgetViewModel.Show(Sample, IReadOnlyList<ClaudeSession>)`, `.SelectedMetric`, `.Mode` (`Card, More, Pill`); `Placement.Clamp(Rect widget, IReadOnlyList<Rect> screens) -> Point`

- [ ] **Step 1: Write failing tests** for: headline is the first alert, else `All good`; the plugged-in subtitle; four rows at most, ranked by the selected metric; heat rows; a position on a missing screen moves to a visible one.
- [ ] **Step 2:** Confirm failure. **Step 3:** Implement: single instance, borderless, topmost, not in the taskbar, dragged by header or pill. **Step 4:** Tests pass; screenshot card and pill in light and dark beside the mockup. **Step 5:** Commit.

### Task 4: Ending apps

**Files:** Create `src/MachineWidget.Platform/AppEnder.cs`, `tests/MachineWidget.Tests/AppEnderTests.cs`; modify the view model and window.

**Interfaces — Produces:** `AppEnder.EndAsync(IReadOnlyList<ProcessUse>) -> EndResult` (`Ended, Refused`)

- [ ] **Step 1: Write failing tests** using a child process the test starts: it ends; a matching pid with a different start time is left alive; an access-denied process gives `Refused`.
- [ ] **Step 2:** Confirm failure. **Step 3:** Implement: ask windows to close, wait 3 s, then kill. Rows follow the mockup's `End X?`, `End it`, `Keep`; a refusal shows `Couldn't end X`. **Step 4:** Tests pass. **Step 5:** Commit.

### Task 5: Settings, hotkey, alerts pop-ups

**Files:** Create `src/MachineWidget.App/{SettingsStore,Hotkey,Startup,AlertPresenter}.cs`, `ToastWindow.xaml`, tests for the store and presenter.

**Interfaces — Produces:** `record Settings(Mode, Tab, Metric, bool Startup, bool Sound, AlertLevel Level, KeyGesture Key, Point? Position)`; `SettingsStore.Load()/Save(Settings)`; `AlertPresenter.Update(alerts, quiet) -> IReadOnlyList<Alert>` (new ones to pop)

- [ ] **Step 1: Write failing tests** for: a corrupt file gives defaults; saving is atomic; each alert pops once and again only after being absent for more than 4 updates; `cpu` never pops; quiet lasts one hour.
- [ ] **Step 2:** Confirm failure. **Step 3:** Implement. Startup uses the current user's `Run` key; a hotkey already taken by another app shows `Already in use`; pop-ups close after 10 s except `ask`. **Step 4:** Tests pass. **Step 5:** Commit.

### Task 6: History and Health tabs

**Files:** Create `src/MachineWidget.App/HistoryChart.cs`, `src/MachineWidget.Platform/HealthReader.cs`, tests for both.

**Interfaces — Produces:** `HealthReader.ReadAsync() -> IReadOnlyList<HealthRow(string Name, string Text, HealthState State)>`

- [ ] **Step 1: Write failing tests** for: scrub position to sample index and strip, clamped at both ends; a short history draws without error; battery wear 34428/52007 reads `It holds 66% of what it did when new.`; a failed source reads `Couldn't check` and leaves the others intact.
- [ ] **Step 2:** Confirm failure. **Step 3:** Implement the five-strip chart as one `FrameworkElement.OnRender`, plus keyboard scrubbing. **Step 4:** Tests pass; screenshot. **Step 5:** Commit.

### Task 7: Claude Code and Dev tab

**Files:** Create `src/MachineWidget.Platform/{ClaudeSessions,ClaudeUsage,DevServers,TerminalFocus}.cs`, `src/MachineWidget.App/StatusLineCommand.cs`, tests for each.

**Interfaces — Produces:** `ClaudeSessions.Read() -> IReadOnlyList<ClaudeSession>`; `ClaudeUsage.Read(sessionId) -> Usage?(double Cost, double? Context, double? FiveHour)`; `DevServers.Read() -> IReadOnlyList<DevServer(string Name, int Port, int Pid, long Started)>`; `TerminalFocus.Open(int pid) -> bool`

- [ ] **Step 1: Write failing tests** for: `busy` is Working, `waiting` is Asking, busy→idle is Finished until opened, any other value is Idle; a half-written file keeps the last good value; a dead pid is dropped; null or missing usage fields show `–`.
- [ ] **Step 2:** Confirm failure. **Step 3:** Implement. `TerminalFocus` walks up the parent chain to the first process with a window.
- [ ] **Step 4:** Tests pass. **Step 5: Live check** with a real session: working, waiting, finished and Open terminal. If `waiting` is not reported, stop and ask the user before adding any hook. **Step 6:** Commit.
- [ ] **Step 7:** Back up `~/.claude/settings.json`, add `statusLine`, confirm usage arrives, then remove the two hook entries. Every other key must be unchanged.

### Task 8: Install and prove the budget

**Files:** Create `scripts/install.ps1`, `scripts/measure.ps1`, `README.md`

- [ ] **Step 1:** `install.ps1` publishes to `%LOCALAPPDATA%\Programs\MachineWidget` and starts it; running it again upgrades in place.
- [ ] **Step 2:** `measure.ps1` samples for 30 s and fails over 120 MB or 1% CPU. Run it on the installed build and fix the cause if it fails.
- [ ] **Step 3:** Whole-branch review, then commit. Do not push.
