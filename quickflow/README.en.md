> QuickFlow now lives in its own repository: **https://github.com/kayrakok/quickflow** · [⬇ Download](https://github.com/kayrakok/quickflow/releases/latest)

# QuickFlow

**One box, endless flow.** QuickFlow is a fast, local, privacy-first universal helper for Windows 10/11.
Press `Alt+Space` and type: calculate, convert units and currencies, open apps/files/windows, take notes,
start timers, make QR codes, transform text and reach your clipboard history.

[Türkçe README](README.md) · [User guide](docs/USER_GUIDE.md) · [Changelog](CHANGELOG.md)

## Highlights

| Module | What it does |
|---|---|
| Universal launcher | Apps (Start menu + Microsoft Store), open windows, files and folders; typo-tolerant fuzzy search; ranking that learns what you use; custom commands and aliases |
| Smart calculator | Safe parser (never executes code), percentages (`250 + 18%`), functions, hex/binary, date math (`today + 45 days`), loan/VAT/compound interest/discount |
| Unit converter | 10 categories: length, mass, temperature, area, volume, speed, data, time, energy, pressure |
| Currency converter | Free ECB reference rates (Frankfurter, fallback open.er-api.com), local cache, works offline, always shows date and source; old rates are never shown as live |
| Clipboard manager | Text/link/image history, search, pin, filters, retention, sensitive-data detection, per-app exclusion, can be turned off completely |
| Text tools | Case, line tools, URL/Base64/HTML encoding, MD5/SHA, JSON validation, slug, UUID, text compare |
| QR Studio | Text, URL, Wi-Fi, email, phone/SMS; PNG export; size and error-correction options |
| Quick notes | Autosave, categories, pinning, `note …` from the launcher |
| Timer & stopwatch | Multiple timers, presets, laps, notification and sound |
| File actions | Info, hashes (MD5/SHA-1/SHA-256/SHA-512) and verification, reveal, copy path, batch rename with preview (never overwrites, undoable) |

Dark and light themes, Turkish (default) and English UI, fully keyboard-driven, single instance and system tray.

## Example queries

```
250 / 5                 → = 50
100 usd try             → converted amount (with rate date and source)
10 km mile              → 6.213712 mi
qr https://example.com  → QR preview, Enter copies the image
timer 15m               → 15-minute timer
uuid                    → new UUID
hash hello              → SHA-256 (md5/sha1/sha512 too)
json {"a":1}            → validate and format
note new idea           → quick note
app chrome              → open the app
file report.pdf         → find the file
```

## Install

Requirements: 64-bit Windows 10 (1809) or Windows 11. No .NET installation **needed** (the package ships its runtime).

- **Installer:** `QuickFlow-<version>-Setup-x64.exe` — no admin rights, installs to `%LOCALAPPDATA%\Programs\QuickFlow`,
  adds a Start menu shortcut and optionally starts with Windows. Uninstall from “Apps & features”; your data is kept
  unless you choose otherwise. Silent: `Setup.exe /S [/AUTOSTART=0]`, `Uninstall.exe /S [/REMOVEDATA]`.
- **Portable ZIP:** extract `QuickFlow-<version>-win-x64-portable.zip` and run `QuickFlow.exe`. Because of `portable.txt`,
  all data stays in the `Data` folder next to it.

Verify downloads with `SHA256SUMS.txt`. The packages are not code-signed; Windows SmartScreen may warn on first run
(“More info → Run anyway”).

## Privacy & security

- All data stays on this computer (`%LOCALAPPDATA%\QuickFlow`, or `Data` in portable mode).
- No telemetry, analytics, accounts or cloud sync. The only network use is downloading exchange rates (can be turned
  off); no user data is ever sent.
- Clipboard history skips password-like text, card numbers (Luhn), IBANs, Turkish ID numbers, JWT/API keys, private
  keys and one-time codes, content copied from password managers and content marked “do not monitor”.
- What you type is never executed as code. The launcher runs only known action types (allowlist); only `http`, `https`
  and `mailto` addresses are opened; system commands use fixed arguments and destructive ones ask first.
- Database queries are parameterized; file operations are protected against path traversal and never delete or
  overwrite without consent.
- Log files never contain what you copy or type.

## Build from source

Requires the .NET 10 SDK. Works on Windows, or on Linux/macOS (cross-compiling for Windows).

```bash
dotnet test --project tests/QuickFlow.Tests          # cross-platform tests
dotnet test --project tests/QuickFlow.WindowsTests   # Windows only
build/build.sh            # Linux/macOS: app folder, ZIP, installer, SHA256SUMS in dist/
pwsh build/build.ps1      # Windows
```

The installer needs NSIS (`makensis`). To run with an isolated data folder during development:
`QuickFlow.exe --data-dir C:\temp\qf`.

## License

MIT — see [LICENSE](LICENSE). Contributions: [CONTRIBUTING.md](CONTRIBUTING.md).
