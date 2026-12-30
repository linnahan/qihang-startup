# Qihang Startup Manager

![Qihang Startup Manager](docs/images/banner.png)

**A visual, explainable and reversible startup manager for Windows**

[中文](README.md) · C# · WinForms · WebView2 · .NET Framework 4.8 · MIT

> Qihang brings together startup entries scattered across the Registry, Task Scheduler, Windows services and Startup folders. Every entry is explained in plain language — what it is, how it affects boot time, and whether it is safe to disable — and every change can be undone or restored.

## Screenshots

![Qihang main window — UI mockup](docs/images/overview.png)

> The images in this README are **UI mockups with fictional demo data**. Real data comes from the machine the app is running on.

![Qihang workflow — UI mockup](docs/images/workflow.png)

## Why this project

Windows startup items live in several places: `Run` keys under `HKCU`/`HKLM`, logon-triggered scheduled tasks, automatically started services, and the Startup folders. Most users only notice that "boot is slow", without an easy way to know what a given entry does or what happens if it is disabled.

Qihang is built around four ideas:

- **Understandable** — each entry includes its purpose, startup impact and a recommendation, not just a filename.
- **Reversible** — toggles read back the actual state, every change is logged, recent actions can be undone, and a global reverse-restore brings back items this tool disabled.
- **Safe by default** — protected system entries are read-only, high-impact changes require a second confirmation, and nothing is changed silently.
- **Local-first** — scanning and changes happen entirely on the local machine. No telemetry, no external service.

## Features

### Four sources of startup items

| Category | What it covers |
|---|---|
| **Logon startup items** | Programs launched after sign-in via Registry `Run` keys and similar locations |
| **Scheduled tasks** | Tasks triggered by logon or boot |
| **System services** | Services configured to start automatically |
| **Startup folders** | Shortcuts and programs in the per-user and common Startup folders |

### Every entry explained

A built-in knowledge base provides three pieces of information for each item:

- **What it is** — name, publisher or service description, path and source;
- **Impact on startup** — whether it stays resident, slows sign-in, or is tied to hardware/drivers;
- **Recommendation** — safe to disable, can be disabled, handle with care, or system-protected (read-only).

Unknown entries are labelled as such rather than being described with guesses.

### Safe, auditable toggles

- **Protected items stay read-only** — core components, drivers, OEM components and critical services are marked protected and cannot be switched off.
- **Second confirmation for high-impact items** — disabling something that may affect networking, input, audio, security or boot-critical paths first shows the impact and defaults to "keep enabled".
- **State read-back** — after every action the app reads the real state again instead of trusting a command's exit code alone.
- **Audit trail** — time, target, action and result of each change are recorded and viewable in the app.
- **Undo and reverse restore** — recent actions can be undone from the bottom bar, and a global reverse restore returns every item this tool disabled to its captured original state.
- **Service restores preserve details** — disabling a service sets its startup type to Manual; undo/restore puts back the original startup type and delayed-start flag.
- **Uninstall reminder** — if items are still disabled by this tool, restore them in the app before uninstalling.

Disabling startup is not uninstalling: the program stays on disk and simply stops launching on the next boot or sign-in.

### Modern local interface

- A WebView2-hosted HTML/CSS/JS interface provides an overview page, category lists, a detail drawer, confirmation dialogs, operation history and a dark theme.
- All system reads and writes are implemented in the C# backend; the front end only displays state and sends commands.
- The two sides communicate via `window.chrome.webview.postMessage`. The app makes no network requests and uploads nothing.
- The executable requires administrator privileges (`requireAdministrator`) because reading certain services and modifying system-level entries needs elevation; expect a UAC prompt on launch.

## Architecture

```text
┌──────────────────────────────────────┐
│ WebView2 (HTML / CSS / JS)           │  overview · lists · details · dialogs · undo · history
└──────────────────┬───────────────────┘
                   │ window.chrome.webview.postMessage
┌──────────────────▼───────────────────┐
│ C# WinForms host (.NET Framework 4.8)│  MainForm / AppApi / Catalog
│                                      │  Scanner / StateStore / TaskUtil
└──────────────────┬───────────────────┘
                   │ Win32 / COM / WMI / schtasks / SCM
┌──────────────────▼───────────────────┐
│ Registry · Task Scheduler · Services │
│ Startup folders                      │
└──────────────────────────────────────┘
```

- **Scanning** — the backend enumerates the four sources; entries that cannot be read or require more privileges are flagged individually instead of failing the whole scan.
- **Explanation** — `Catalog` and scanner rules match known names, paths, publishers and service metadata against the knowledge base.
- **Apply and roll back** — `AppApi` performs toggles; `StateStore` persists user changes, captured original state and the audit log to the local data directory for undo and restore.

## Requirements

- Windows 10 or Windows 11, x64.
- .NET Framework 4.8 (included with Windows 10 1903+ and Windows 11).
- Microsoft Edge WebView2 Runtime. The installer checks for it and offers guidance/download if it is missing.
- Administrator privileges for reading and modifying services and scheduled tasks outside the protected read-only set.

## Install and uninstall

### From a release package

1. Download and extract the release zip (when provided under GitHub Releases).
2. Run `安装启航.cmd` (Install) or execute `pack\install.ps1`.
3. The installer requests elevation, validates the package contents and installs into the per-user program directory:

   ```text
   %LOCALAPPDATA%\Programs\QihangStartup
   ```

4. Setup creates the desktop shortcut "启航 · 开机自启管家" and the Start Menu entry "启航开机自启管家".

> This repository contains source code, UI and packaging assets only — `dist\`, the WebView2 SDK and release zips are not committed.

### Data and removal

- Runtime data lives in `%LOCALAPPDATA%\QihangStartup`: `state.json` (captured originals), `audit.json` (history), logs and the WebView2 cache.
- `卸载启航.cmd` or `pack\uninstall.ps1` removes the app and shortcuts. **The data directory is kept by default**; delete it manually for a full cleanup.
- If items are still disabled by Qihang before uninstalling, restore them in the app first — otherwise they may stay disabled.

## Usage

1. **Overview** — start with the overview page to see counts per category, flagged high-impact items and recent actions.
2. **Browse** — switch between Logon startup items, Scheduled tasks, System services and Startup folders. Each row shows the name, risk rating and current state.
3. **Details** — click an entry to see its full path, publisher/service description, why it is listed, and the "what it is / impact on boot / recommendation" explanation.
4. **Toggle** — ordinary items can be switched directly. High-impact items ask for confirmation first. Protected items stay read-only.
5. **Verify** — the app reads the real state after every action and records the result in the audit log.
6. **Undo or restore** — undo recent actions from the bottom bar, or use the global reverse restore to return everything this tool has changed.
7. **Theme** — toggle the dark/light theme in the top-right corner; the preference is saved locally.

## Build from source

### Dependencies

- Windows 10/11 x64;
- the compiler that ships with .NET Framework 4.8: `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`;
- Microsoft.Web.WebView2 NuGet package extracted into `vendor\webview2\pkg\`, containing at least:

```text
vendor\webview2\pkg\lib\net462\Microsoft.Web.WebView2.Core.dll
vendor\webview2\pkg\lib\net462\Microsoft.Web.WebView2.WinForms.dll
vendor\webview2\pkg\runtimes\win-x64\native\WebView2Loader.dll
```

### Build

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` invokes `csc.exe` to compile `src\*.cs` (x64, winexe, optimized) into `dist\QihangStartup.exe`, copies the WebView2 DLLs, app icon, `ui\*` and the embedded guide. `vendor\`, `dist\`, `release\` and `test\` are local build/verification artifacts and are ignored by Git.

### Packaging a release

1. Copy `dist\*`, `pack\install.ps1`, `pack\uninstall.ps1`, the Chinese/English batch entries and `pack\使用说明.html` into one release folder.
2. Generate `SHA256SUMS.txt` and zip the folder.
3. To rebuild the illustrated guide:

   ```powershell
   python build-guide.py <output.html> <screenshots-dir>
   ```

   The script replaces screenshot placeholders in `pack\guide.template.html` with inline images, producing a self-contained HTML guide.

## Repository layout

```text
├─ src\                   C# backend
│  ├─ Program.cs          entry point
│  ├─ MainForm.cs         WinForms host and WebView2 message bridge
│  ├─ Scanner.cs          scans the four sources, risk rules and knowledge matching
│  ├─ Catalog.cs          explanations and recommendations
│  ├─ AppApi.cs           toggle / undo / restore API
│  ├─ StateStore.cs       local state and audit log
│  ├─ TaskUtil.cs         scheduled-task and service helpers
│  ├─ Native.cs           Win32 / P/Invoke wrappers
│  └─ other models/utilities
├─ ui\                    WebView2 front end (index.html / styles.css / app.js)
├─ assets\                application icons
├─ pack\                  installer, uninstaller, guide template and batch entry points
├─ docs\images\           README artwork
├─ build.ps1              build script
├─ build-guide.py         builds the self-contained HTML guide
├─ LICENSE                MIT License
└─ README.md / README.en.md
```

## Notes and caveats

- Qihang edits **real system startup configuration**. Disabling an entry changes whether that program or service starts next time; read the impact explanation first.
- Protected/high-impact classification uses heuristics (name, path, service type, publisher) and cannot cover every machine. If unsure about an entry, leave it as is or look up what it belongs to.
- Only scheduled tasks recognized as logon/boot-triggered are listed; other business schedules are left untouched.
- Some entries are read-only because they are protected or because the current token lacks enough rights.
- There is no cloud sync, auto-update or online backup. Back up `state.json` and `audit.json` yourself if you want to keep the records.

## License

[MIT License](LICENSE), Copyright (c) 2026 linnahan.

Third-party runtime components (such as WebView2) remain under their own licenses; include their notices when distributing a release.
