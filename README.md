<div align="center">
  <img src="assets/icons/cat.png" alt="Sticky logo" width="84" height="84" />
  <h1>Sticky</h1>
  <p>
    <strong>Edge-docked sticky notes and checklists in one lightweight native Windows app.</strong>
  </p>
  <p>
    <a href="dist/Sticky-Preview.zip"><img src="assets/badges/version.svg" alt="Version 0.5.1 preview" /></a>
    <img src="assets/badges/platform.svg" alt="Windows 10 | 11" />
    <img src="assets/badges/csharp.svg" alt="C# .NET 4.x + WPF" />
    <img src="assets/badges/storage.svg" alt="Local-first" />
  </p>
  <p>
    <a href="https://github.com/sponsors/neutron420"><img src="https://img.shields.io/badge/Sponsor_on_GitHub-ea4aaa?style=plastic&logo=githubsponsors&logoColor=white" alt="Sponsor on GitHub" /></a>
    <a href="https://www.buymeacoffee.com/RiteshSingh"><img src="https://img.shields.io/badge/Buy_Me_a_Coffee-FFDD00?style=plastic&logo=buymeacoffee&logoColor=000000" alt="Buy Me a Coffee" /></a>
  </p>
  <p>
    <a href="dist/Sticky-Preview.zip">Download (Windows)</a> ·
    <a href="#building-from-source">Build from Source</a> ·
    <a href="#support">Support</a>
  </p>
</div>

## Opening Sticky

Turn on **Settings → General → Start Sticky with Windows** to launch at sign-in. With **Reopen the last note at launch** enabled, Sticky restores pinned notes and the last active note. When only archived notes remain, it opens the library. Launching Sticky a second time brings the library forward. Closing the laptop lid usually resumes the existing session, so use **Ctrl + Alt + L** to show the library at any time.

**MCP permissions in 0.5.1** — Enabling MCP grants read access. Existing users who want agents to edit notes must explicitly enable **Settings → MCP → Allow agents to create and edit notes** once after upgrading. The earlier default write permission is no longer inherited.

## Use your own templates

Click the arrow beside **New note** for a blank note, a built-in layout or a saved template. You can also right-click **+** on the edge deck.

1. Open **Settings → Templates** and choose **+ New**. To reuse an existing note, select it in the library and choose **… → Save as template**.
2. Enter a unique name, an optional title and the starting text. Use `{date}` for a short date, `{iso}` for a year-month-day date, or `- [ ]` for an unchecked task.
3. Choose **Use for new notes** if you want this layout for the New note button and shortcut. Select **Save template**.

Use **Reset** to restore a built-in template or **Delete** to remove a custom one. Existing notes stay unchanged. Templates are local to your library and included in JSON backups. Folder sync transfers notes only.

## Features

| Area | Capabilities |
| --- | --- |
| **Edge deck** | Slim glowing capsule strip flush on right, left, or bottom edges across every display; drag tabs to reorder, Shift/cross-drag to dock with edge guides, wheel scroll, drag-and-drop capture (text, URLs, `.txt`/`.md` files), monitor hot-plug rebuild |
| **Writing** | Floating resizable notes with multi-note pinning, eight pastel colours, six fonts (default Patrick Hand) with live preview, adaptive dark paper, inline Find (`Ctrl+F`), slim auto scrollbar, safe `Ctrl+Click` URLs, failed-save header banner |
| **Checklists & templates** | Type `[] ` or press `Ctrl+Enter` / `Ctrl+Shift+T` for rounded checkboxes with wrapped strikethrough, Enter auto-continue, live `done/total` counter, one-click **Carry over unchecked tasks**, and 3 plain-text templates (**Daily priorities**, **Meeting notes**, **Debug scratchpad**) |
| **Privacy & startup** | Optional **Start Sticky with Windows** toggle and **Hide notes from screen sharing & screenshots** (`SetWindowDisplayAffinity`) across decks, notes, library, and settings |
| **Library & recovery** | Two-pane XAML library with native Lucide vector icons, full-text search, `All` / `Active` / `Archived` / `Tasks` filters, multi-select actions, duplicate, archive/restore, word count, 10-second undo surviving restart, Markdown import/export (`- [ ]`, `- [x]`, `- [X]`), JSON merge & backups |
| **Sync** | Opt-in folder sync (e.g. OneDrive) with 15-second checks, manual **Sync now**, conflict copies, configurable history retention (`7`/`30`/`90` days or keep all), and optional **AES-256-CBC + HMAC-SHA256** passphrase encryption |
| **Local MCP (AI agents)** | Opt-in local stdio MCP server (`Sticky.exe --mcp`) + current-user Windows Named Pipe bridge for **Claude Code**, **Codex**, **Antigravity**, **Grok Build**, and **Devin** with a big master switch, real agent logos, 7 safe tools, voice-to-agent handoff, and zero open TCP ports |
| **Licensing & updates** | Separate paid build path using Polar lifetime licences (3 PCs, `valid` + `status` verification, DPAPI cache, offline read/edit/export), Inno Setup installer script (`scripts/Sticky.iss`), Authenticode signing hooks, and signed HTTPS update checks |

## Highlights

- **Tiny, native Windows app (WPF + .NET Framework 4.x):** no Electron, Chromium, or external runtime dependencies—compiles to a single ~228 KB executable beside its bundled font asset.
- **Zero visual clutter:** warm pastel paper, custom rounded controls, crisp native Lucide vector icons (`src/UI/Icons.cs`), and an unobtrusive frosted capsule edge strip that never steals focus.
- **Local-first by default:** notes stay in `%LOCALAPPDATA%\Sticky\notes.json` (with `.bak` backup) and optional custom local folder redirection—no account, no ads, no telemetry.
- **Windows-ready UX:** Start Menu, Windows Search, and **Settings → Apps → Installed apps** registration via `scripts/Install-Sticky.ps1` (per-user, no admin required).

## Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+Alt+N` | New note (global, remappable) |
| `Ctrl+Alt+L` | All notes library (global, remappable) |
| `Ctrl+Alt+A` | Archive active note (global, remappable) |
| `Ctrl+Alt+H` | Hide or show notes and tabs (global, remappable) |
| `Ctrl+Alt+O` | Reopen last active note (global, remappable) |
| `Ctrl+Enter` / `Ctrl+Shift+T` | Add or toggle checkbox |
| `Ctrl+F` | Find inside open note or library (`Enter` / `Shift+Enter` / `F3`) |
| `Ctrl+Click` | Open `http://` or `https://` link in browser |
| `Esc` | Close find bar, active note, or library |
| `Ctrl+,` / `Ctrl+Q` | Settings / Quit Sticky (when a Sticky window is focused) |

## Getting Started

Download or extract [Sticky-Preview.zip](dist/Sticky-Preview.zip) and run `Sticky.exe` with the `assets` folder beside it, or register it in Windows Search, Start Menu, and Installed Apps:

```powershell
.\scripts\Install-Sticky.ps1
```

To unregister Sticky (and remove its startup entry) without deleting your notes in `%LOCALAPPDATA%\Sticky`:

```powershell
.\scripts\Install-Sticky.ps1 -Uninstall
```

## Building from Source

Requirements:

- Windows 10/11 with .NET Framework 4.x (`csc.exe`) and WPF (installed with Windows).
- Windows PowerShell 5.1 or PowerShell 7 (no package restore needed).
- Optional: Inno Setup 6 for `-Installer` and Windows SDK `signtool.exe` for code signing.

```powershell
.\scripts\Build-Sticky.ps1 -Test -Package
```

See [Building and testing](docs/Development.md) for Polar paid build flags (`-Organization`, `-Benefit`, `-SupportEmail`), installer generation (`-Installer`), Authenticode signing (`-CertThumbprint` / `-PfxPath`), and update feeds.

## Project Layout

| Directory | Purpose |
| --- | --- |
| [dist](dist/) | Windows preview executable and portable ZIP release |
| [docs](docs/) | User guide, build docs, release status, and rendered screenshots |
| [src/Core](src/Core/) | Lifecycle, saved data, startup/privacy helpers, templates, tray menu, and hotkeys |
| [src/UI](src/UI/) | Lucide icons, edge deck with drop capture, multi-note editor, task/URL overlay, library, and settings |
| [src/Services](src/Services/) | Local MCP bridge (`Mcp.cs`), encrypted/pruned folder sync, merge, Markdown export, Polar licensing, and signed updates |
| [assets](assets/) | Cat logo/icon, Patrick Hand typeface, and SIL OFL 1.1 font licence |
| [scripts](scripts/) | Build, signing, Inno Setup installer (`Sticky.iss`), registration (`Install-Sticky.ps1`), and formatting scripts |
| [tests](tests/) | Isolated Windows smoke tests (`PREVIEW` and `PAID` modes) |

## Documentation

- [User guide](docs/User-Guide.md)
- [Building and testing](docs/Development.md)
- [Polar licensing plan](docs/Polar-Licensing-Plan.md)
- [Release status](docs/Release-Status.md)

## Support

If Sticky helps your daily workflow, consider supporting development:

<p>
  <a href="https://github.com/sponsors/neutron420"><img src="https://img.shields.io/badge/Sponsor_on_GitHub-ea4aaa?style=plastic&logo=githubsponsors&logoColor=white" alt="Sponsor on GitHub" /></a>
  <a href="https://www.buymeacoffee.com/RiteshSingh"><img src="https://img.shields.io/badge/Buy_Me_a_Coffee-FFDD00?style=plastic&logo=buymeacoffee&logoColor=000000" alt="Buy Me a Coffee" /></a>
</p>

## Fonts & Notes

Sticky bundles [Patrick Hand](assets/fonts/OFL.txt) by Patrick Wagesreiter under the SIL Open Font License 1.1. The preview build is unlocked, unsigned, and intended for testing.

---

<div align="center">

Built by **Ritesh Kumar Singh** ([@neutron420](https://github.com/neutron420)) · Windows Desktop · Sticky `0.5.1`

</div>
