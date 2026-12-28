# Sticky for Windows

## First launch

Extract the ZIP before opening `Sticky.exe`. If Purr is still running, right-click its cat icon in the system tray and choose **Quit Purr**. Sticky copies the old library on first launch while leaving the original in `%LOCALAPPDATA%\PurrNotes`. If no library exists yet, a fresh note opens right away.

To make Sticky appear in **Windows Search**, the **Start Menu**, and **Settings → Apps → Installed apps**, run `.\scripts\Install-Sticky.ps1` (per-user, no admin required). Run `.\scripts\Install-Sticky.ps1 -Uninstall` to unregister it (and remove its startup entry) without deleting your notes.

## Startup and reconnecting

**Start Sticky with Windows** registers the current executable for your Windows sign-in. If you move the portable folder, turn that option on again from its new location. With **Reopen the last note at launch** enabled, an archive-only library opens instead of leaving you with just a tray icon. With it disabled, the edge strip and tray remain available. Launching Sticky again shows the library. Waking from sleep does not trigger a new Windows sign-in launch.

MCP starts with writing turned off. After upgrading from 0.5.0, explicitly turn on **Allow agents to create and edit notes** if you want write access. A failed save returns an error and rolls back the attempted MCP change.

## Use your own templates

Click the arrow beside **New note** for a blank note, a built-in layout or a saved template. You can also right-click **+** on the edge deck.

1. Open **Settings → Templates** and choose **+ New**. To reuse an existing note, select it in the library and choose **… → Save as template**.
2. Enter a unique name, an optional title and the starting text. Use `{date}` for a short date, `{iso}` for a year-month-day date, or `- [ ]` for an unchecked task.
3. Choose **Use for new notes** if you want this layout for the New note button and shortcut. Select **Save template**.

Use **Reset** to restore a built-in template or **Delete** to remove a custom one. Existing notes stay unchanged. Templates are local to your library and included in JSON backups. Folder sync transfers notes only.

## Write and organise

Hover the glowing capsule strip on your desktop edge. Click a tab to write or click **+** for a new note. When you have no active notes, clicking the resting **+** strip creates one immediately. Turn the mouse wheel over a crowded stack to browse more tabs.

- **Reorder tabs:** drag a tab along the edge.
- **Move the stack:** drag the strip, hold `Shift` while dragging a tab, or drag a tab more than 42 px away from the edge toward a highlighted guide on the right, left, or bottom.
- **Drag-and-drop capture:** drop selected text, a URL, or `.txt`/`.md` files straight onto the edge strip to create or import notes instantly.
- **Templates:** right-click the **+** button in the fanned deck, the **+ New note** button in the Library, or open **New from template** in the tray/library menu for **Daily priorities**, **Meeting notes**, or **Debug scratchpad**.
- **Pin multiple notes:** click the pin icon in the top-right corner of a note so it stays open side-by-side when switching tabs or opening new notes.
- **Find inside a note:** press `Ctrl+F` to open the inline find bar (`Enter`/`F3` next, `Shift+Enter`/`Shift+F3` previous, `Esc` to close).
- **Open links:** `Ctrl+Click` any `http://` or `https://` URL inside a note to open it in your browser.
- **Carry over unfinished tasks:** right-click a checklist note (or open the Library `⋯` menu) and choose **Carry over unchecked tasks** to move remaining `☐` items into a fresh note and archive the old one.

| Shortcut | Action |
| --- | --- |
| `Ctrl + Alt + N` | New note (global) |
| `Ctrl + Alt + L` | Search active and archived notes (global) |
| `Ctrl + Alt + A` | Archive the active note (global) |
| `Ctrl + Alt + H` | Hide or show notes and tabs (global) |
| `Ctrl + Alt + O` | Reopen your last active note (global) |
| `Ctrl + Enter` or `Ctrl + Shift + T` | Add or toggle a checkbox |
| `Ctrl + F` | Find inside the open note or library |
| `Ctrl + Click` | Open `http://`/`https://` link in browser |
| `Esc` | Close find bar, active note, or library |
| `Ctrl + ,` | Open Settings (when a Sticky window is focused) |
| `Ctrl + Q` | Save and quit Sticky (when a Sticky window is focused) |

Type `[] ` at the start of a line for a checkbox. Click the square to toggle it; completed items show a faded strikethrough. Pressing `Enter` on a checklist item continues the list unless turned off in Settings. Backspace right after a box or Delete before a box removes it. A subtle scrollbar appears automatically when a note overflows.

## Settings

Right-click the edge strip or click the gear icon in the All notes sidebar.

- **General:** screen edge, topmost behaviour, **Start Sticky with Windows**, **Hide notes from screen sharing & screenshots**, reopening the last note at launch, reduce motion, tab collapse delay, and resetting note size/position.
- **Writing:** font (six choices with live sample), text size, default new-note colour, date/time format, dark paper matching Windows dark mode, and automatic checklist continuation.
- **Shortcuts:** global shortcut toggle, remapping for all five global commands, and local shortcut reference.
- **Library:** import/export Markdown, merge an existing JSON library, open the notes folder, move the library to a private local folder (cloud-synced folders are blocked here), or save a backup.
- **Sync:** enable/disable folder sync, pick a folder, **Sync now**, **History retention** (`7`/`30`/`90` days or keep all) + **Prune old history now**, and an optional **sync passphrase** (AES-256 + HMAC encryption for new sync records, stored locally with Windows DPAPI).
- **MCP:** big master switch (**off by default**) enabling the local stdio + Windows Named Pipe MCP server (`Sticky.exe --mcp`), read/write and auto-focus toggles, and dedicated agent cards with real brand logos and one-click **Copy** snippets for **Claude Code**, **Codex**, **Antigravity**, **Grok Build**, and **Devin**, plus an agent handoff rule for `CLAUDE.md` / `AGENTS.md`.
- **Licence:** shows preview status, or activates/removes a PC in a configured paid build. The licence key input supports `Ctrl+C`, `Ctrl+V`, `Ctrl+X`, and `Ctrl+A`.
- **Updates:** daily signed update check toggle and manual **Check for updates…** button (requires a configured feed).
- **About:** version (`0.5.1`), font credit, optional support email, and this user guide.

## Library and recovery

Double-click the tray icon to open the two-pane library. Search titles, timestamps, and full text, and filter by **All**, **Active**, **Archived**, or **Tasks**. Select multiple rows with `Ctrl` or `Shift` (or **Select all**) to export, archive, restore, or delete them together.

Deletions wait ten seconds before becoming permanent. Clicking the undo chip under the deck restores every deletion still inside that window, and restarting Sticky preserves the original deadline. Importing Markdown or plain-text files converts `- [ ] `, `- [x] `, and `- [X] ` into checkboxes.

Your notes are plaintext in `%LOCALAPPDATA%\Sticky\notes.json`, with the previous save in `notes.json.bak`. If a save fails, a warning remains in open note headers and quitting lets you retry, keep working, or quit without saving.

## Optional folder sync

Choose the same private, locally available OneDrive folder on both Windows PCs and enable sync. Sticky writes a **Sticky Sync** subfolder and checks it every 15 seconds (or immediately when clicking **Sync now**). Close a note to accept incoming edits from another PC. Concurrent edits create a `(conflict copy)` note so neither version is lost.

**Privacy:** without a passphrase, sync records are plaintext. Set the same **optional sync passphrase** on every PC to encrypt new sync records with AES-256-CBC + HMAC-SHA256 before they reach your cloud folder. Old superseded snapshots are pruned automatically based on **History retention** while keeping every active note’s latest record. Sync is experimental—keep a separate backup.

## Licence

The preview build works without a key. In a configured paid build, activate or remove the PC under **Settings › Licence**. Without activation you can still read, edit, archive, and export existing notes; creating and importing notes require activation. If you lose your key in a paid build, retrieve it from the Polar customer portal using your purchase email.
