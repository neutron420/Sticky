# Sticky

A lightweight Windows tray app for quick edge-docked notes, inspired by [Notic](https://www.usenotic.xyz/) (through 1.3.2). Hover the slim glowing capsule strip on any screen edge to fan out your tabs, click a tab to write, and get back to work.

**Start** by extracting the [portable ZIP](dist/Sticky-Preview.zip) and opening `Sticky.exe`, or running [Sticky.exe](dist/Sticky/Sticky.exe) with its `assets` folder beside it. Run `./scripts/Install-Sticky.ps1` to add Sticky to Windows Search, the Start Menu, and **Settings → Apps → Installed apps**.

![Sticky note editor](docs/screenshots/preview.png)

## Features (0.4.0 preview)

| Area | Highlights |
| --- | --- |
| Edge deck | Slim glowing capsule strip flush on right/left/bottom edges, drag-to-reorder tabs, Shift/cross-drag to dock with edge highlight guides, wheel scroll, drag-and-drop capture (text, URLs, `.txt`/`.md` files), empty-strip `+` click, monitor hot-plug rebuild |
| Writing | Floating resizable notes with **multi-note pinning**, eight pastel colours, six fonts (default Patrick Hand) with live preview, adaptive dark paper, inline **Find (`Ctrl+F`)**, slim auto scrollbar, clickable **`Ctrl+Click` URLs**, inline failed-save warning, **3 plain-text templates** |
| Checklists | Type `[] ` or press `Ctrl+Enter` / `Ctrl+Shift+T`, rounded rendered checkboxes with wrapped strikethrough, click-to-toggle, auto-continue on Enter, live `done/total` counter, one-click **Carry over unchecked tasks**, clean tab/library labels |
| Privacy & startup | Optional **Start Sticky with Windows** toggle and **Hide notes from screen sharing & screenshots** (`SetWindowDisplayAffinity`) |
| Library & recovery | Two-pane XAML library with Lucide vector icons, full-text search, `All` / `Active` / `Archived` / `Tasks` filters, multi-select actions, duplicate, archive/restore, word count, 10-second undo surviving relaunch, Markdown import/export (`- [ ]`, `- [x]`, `- [X]`), JSON merge & backup |
| Sync | Opt-in folder sync (e.g. OneDrive) with 15-second checks, manual **Sync now**, conflict copies, **history retention pruning** (`7`/`30`/`90` days or all), and optional **AES-256 + HMAC passphrase encryption** |
| Licensing, installer & updates | Polar lifetime licence (3 PCs, `valid` + `status` verification, friendly 403/404 errors, non-personal PC label, DPAPI cache, `Ctrl+C/V/X/A` key box), Inno Setup installer script (`scripts/Sticky.iss`), optional Authenticode signing hooks, and signed HTTPS update checks |

![Sticky two-pane library](docs/screenshots/library.png)

## Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+Alt+N` | New note (global, remappable) |
| `Ctrl+Alt+L` | All notes library (global, remappable) |
| `Ctrl+Alt+A` | Archive active note (global, remappable) |
| `Ctrl+Alt+H` | Hide or show notes and tabs (global, remappable) |
| `Ctrl+Alt+O` | Reopen last active note (global, remappable) |
| `Ctrl+Enter` / `Ctrl+Shift+T` | Add or toggle checkbox |
| `Ctrl+F` | Find inside the open note or library (`Enter` / `Shift+Enter` / `F3` to navigate) |
| `Ctrl+Click` | Open `http://` or `https://` link in browser |
| `Esc` | Close find bar, active note, or library |
| `Ctrl+,` / `Ctrl+Q` | Settings / Quit Sticky (when a Sticky window is focused) |

## Project layout

| Directory | Purpose |
| --- | --- |
| [dist](dist/) | Windows preview executable and portable ZIP release |
| [docs](docs/) | User guide, build docs, release status and rendered screenshots |
| [src/Core](src/Core/) | Lifecycle, saved data, startup/privacy Win32 helpers, templates, tray menu and hotkeys |
| [src/UI](src/UI/) | Lucide vector icons, edge deck with drop capture, multi-note editor, task/URL overlay, library, controls and settings |
| [src/Services](src/Services/) | Encrypted/pruned folder sync, merge, Markdown export, hardened Polar licensing and signed updates |
| [assets](assets/) | Cat icon, Patrick Hand typeface and SIL OFL 1.1 licence |
| [scripts](scripts/) | Build, sign, Inno Setup installer (`Sticky.iss`), registration (`Install-Sticky.ps1`) and formatting scripts |
| [tests](tests/) | Isolated Windows smoke tests (`PREVIEW` and `PAID` modes) |

## Build and install

```powershell
./scripts/Build-Sticky.ps1 -Test -Package
./scripts/Install-Sticky.ps1
```

See [Building and testing](docs/Development.md) for Polar paid build flags, Inno Setup (`-Installer`), Authenticode signing (`-CertThumbprint` / `-PfxPath`), and update feeds.

## Documentation

- [User guide](docs/User-Guide.md)
- [Building and testing](docs/Development.md)
- [Release status](docs/Release-Status.md)

The preview build is unlocked, unsigned, and intended for testing. No landing page or hosted update feed is included.
