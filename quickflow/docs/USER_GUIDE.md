# QuickFlow User Guide

## 1. Getting started

1. Install QuickFlow, or extract the portable ZIP and run `QuickFlow.exe`.
2. On first start the Studio opens with a welcome screen. Afterwards QuickFlow waits in the system tray.
3. Press **Alt+Space** anywhere: the launcher opens on the screen under the mouse pointer.
4. Type, pick with the arrow keys, press **Enter** to run. **Esc** closes.

If another app already uses `Alt+Space`, QuickFlow tells you and opens Settings > Shortcut, where you can pick a free
alternative (e.g. `Ctrl+Alt+Space`, `Alt+Shift+Space`, `Alt+Q`) or record your own combination.

The interface language is Turkish by default; switch to English in Settings > General > Language.

## 2. Launcher keys

| Key | Action |
|---|---|
| Enter | Run the selected result (copy / open for most results) |
| Ctrl+Enter or Shift+Enter | Secondary action (e.g. show in folder, copy with expression) |
| ↑ / ↓, PgUp / PgDn | Move through results |
| Tab | Complete the result into the box |
| Ctrl+C | Copy the selected result's text |
| Alt+1 … Alt+9 | Run result 1–9 directly |
| Ctrl+, | Settings |
| Right click | All actions of a result |
| Esc | Clears the box first, closes when empty |

## 3. Commands

Most things need no keyword: `250/5`, `10 km mile`, `100 usd eur` just work. Keywords force a module:

| Module | Keywords | Example |
|---|---|---|
| Calculator | `=`, `calc` | `= 2^10`, `calc 18% of 250` |
| Dates | — | `today + 45 days`, `2026-01-01 to 2026-06-30`, `days until 2027-01-01` |
| Finance | `loan`, `vat`, `compound`, `interest`, `discount`, `change` | `loan 100000 30 12`, `vat 1500`, `discount 800 25` |
| Units | `convert` | `5 lb kg`, `72 f c`, `1 gb mb` |
| Currency | `fx`, `currency` | `100 usd eur`, `50 € $`, `fx eur` |
| Text | `uuid`, `hash`, `md5`, `sha1`, `sha512`, `base64`, `b64d`, `url`, `urldecode`, `upper`, `lower`, `title`, `slug`, `camel`, `snake`, `kebab`, `pascal`, `count`, `json`, `reverse` | `slug Hello World` |
| QR | `qr` | `qr https://example.com` |
| Timer | `timer`, `alarm`, `remind`, `pomodoro`, `stopwatch` | `timer 15m`, `timer 1h30m tea`, `stopwatch` |
| Note | `note`; list with `notes` | `note pay the bill tomorrow` |
| Clipboard | `clip`, `cb`, `clipboard` | `clip invoice` |
| App | `app`, `open`, `run` | `app chrome` |
| File | `file`, `folder`, `find` | `file report.pdf` |
| Web | `web`, `google`, `g` | `g wpf binding` |

System commands (Lock, Sleep, Restart, Shut down, Sign out, Empty Recycle Bin, Task Manager, Windows Settings…) are
found by name. Shut down, restart, sign out, sleep and emptying the Recycle Bin always ask for confirmation.

### Custom commands and aliases

Settings > Commands & aliases:

- **Custom command:** binds a keyword to a file, folder, program or web address. In a web address `{query}` is
  replaced with what you type. Example: `gh` → `https://github.com/search?q={query}`, then `gh wpf`.
- **Alias:** a short word for a command. Example: `t` → `timer`, then `t 10m`.

## 4. Studio

Open the Studio from the launcher (“Open Studio”), the tray menu or the Start menu shortcut.

- **Clipboard:** search, All/Text/Link/Image/Pinned filters. Enter or double-click copies, Delete removes, Ctrl+P pins.
  “Clear history” keeps pinned items.
- **Notes:** saved automatically as you type. The category field sets the note's category; filter by category in the
  list. Ctrl+N creates a note.
- **Calculator:** live result, session history, loan / VAT / compound growth calculators.
- **Converter:** unit (10 categories) and currency tabs. The banner on the currency tab shows the rate status:
  green = current, yellow = not current (shows how many hours/days ago the rates were fetched), red = no rates.
- **Text tools:** transformations and line-by-line comparison.
- **QR Studio:** choose a type, fill the fields, set size and error correction; save PNG or copy.
- **Timer:** enter a duration (`10m`, `1h30m`, `25:00`) and an optional label, or click a preset. Timers keep
  running when the window is closed.
- **Files:** drop a file to see details, compute hashes and verify against an expected hash.
  The **Batch rename** tab previews rules first (find/replace, regex, prefix/suffix, template `{name} {n} {date} {ext}`,
  case, extension). Conflicting or invalid names are not applied, existing files are never overwritten and “Undo”
  reverts the last run.

## 5. Settings

| Section | Options |
|---|---|
| General | Language, theme (system/dark/light), animations (full/reduced/off), start with Windows, tray icon, hide on focus loss, remember last search, notifications, timer sound |
| Shortcut | Shortcut recorder, status, free alternatives |
| Search | Apps/windows/files, web suggestion and engine, max results, learn from usage, trigonometry unit, folders to index, depth, hidden files, rescan |
| Favorites | Tools shown when the launcher is empty |
| Commands | Custom commands and aliases |
| Clipboard | On/off, sensitive-data filter, images, retention, max items, clear on exit, excluded apps, delete all |
| Currency | Online rates, default currency, rate status and refresh |
| Data & privacy | Data folder (open/change), backup/restore, clear usage history |

### Backup and restore

“Create backup” writes notes, clipboard history, usage data, the rate cache and settings into one `.qfbackup` file.
“Restore” validates the file first (damaged or foreign files are rejected), asks for confirmation and restarts
QuickFlow. The previous files are kept with a `.before-restore` extension.

### Changing the data folder

Your current data is copied to the chosen folder and QuickFlow restarts. If the target already has QuickFlow data it is
not overwritten; that data is used. The old folder is not deleted.

## 6. Command line

| Argument | Effect |
|---|---|
| `--minimized` | Start in the tray without a window (used for start with Windows) |
| `--show` | Open the launcher (forwarded to the running instance) |
| `--studio`, `--settings` | Open the Studio / Settings |
| `--quit` | Quit the running QuickFlow |
| `--data-dir <folder>` | Use another data folder for this run |
| `--smoke-test <folder>` | Isolated end-to-end self test (for CI) |

## 7. Troubleshooting

- **Shortcut does nothing:** check the status in Settings > Shortcut; pick an alternative if it is in use.
- **An app is not found:** Settings > Search > Rescan.
- **Rates “not current”:** check your connection and press “Refresh rates” in the Converter. Shown amounts carry the
  date of the last successful download.
- **Logs:** Settings > About > Open logs (`%LOCALAPPDATA%\QuickFlow\logs`). Logs contain no personal content.
