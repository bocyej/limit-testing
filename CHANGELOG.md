# Changelog

## [1.1.0] - 2026-12-07
### Added
- Create Windows equivalent
- Windows tray app in `windows/` (C#, .NET 8, WPF)
- Panel follows the taskbar's light or dark theme; plan badge uses the Windows accent color
- Right-click menu: Open, Refresh now, Start with Windows, Exit
- `windows/build.ps1` builds a single `LimitTesting.exe`

## [1.0.0] - 2026-12-07
### Added
- Menu bar robot icon
- Popover titled "Limit Testing" with plan badge (e.g. "Pro Plan")
- Next renewal date and days remaining
- Current session (5-hour) usage with reset countdown
- Weekly usage, plus per-model limits when present
- Offers card, shown only when offers exist
- Footer with version, Open chat and Quit
- Shortcuts: Command-R refresh, Command-Q quit
- Reads Claude Code sign-in from the keychain (with file fallback)
- Auto-refresh every 5 minutes, paused during sleep
- Optional renewal day override via `defaults write app.limittesting.mac renewalDay`
