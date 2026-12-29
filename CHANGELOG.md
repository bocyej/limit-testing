# Changelog

## [2.1.3] - 2026-12-29
### Changed
- Update Mac bundle ID; the theme and renewal day go back to their defaults after updating
- Mac uninstaller also removes settings saved under the old bundle ID

## [2.1.2] - 2026-12-29
### Added
- Screenshots of the Mac and Windows apps in the README
### Fixed
- Text in the top row of tiles on Windows is vertically centered, matching the Mac

## [2.1.1] - 2026-12-11
### Added
- Mac build also makes a .dmg; Windows build names the exe with the version
- Uninstall scripts for Mac and Windows
### Changed
- Thicker robot icon lines
- Windows tray icon has a soft outline so it shows on any taskbar
### Fixed
- Mac no longer keeps asking for keychain access to read the Claude sign-in
- Windows build finds the version even when only the windows folder is copied

## [2.1.0] - 2026-12-09
### Added
- Light theme
- Theme switch (Light, Auto, Dark) at the bottom of the panel; Auto is the default
### Changed
- Even padding in every tile
- Renewal date and days remaining use the same size and line up
- 8-point gaps between tiles on Mac, matching Windows
### Removed
- Offers and free resets: they weren't being read from any service

## [2.0.0] - 2026-12-08
### Added
- ChatGPT (Codex), Gemini (Gemini CLI) and Copilot tabs, alongside Claude
- Tabs only for signed-in services, remembered between launches; Cmd/Ctrl+1 to 4 switch tabs
- Open button for each service's chat
- "Usage not reported" and "No AI tools found" screens
- Space Mono font, downloaded at build time, with a fallback
- Windows tray tooltip lists each service's usage
### Changed
- New dark design on Mac and Windows: tiles, dotted progress bars, uppercase labels
- Renewal shows as "Renews on" and "Days remaining" tiles
- Each service refreshes on its own
### Removed
- Light theme and taskbar-matched panel on Windows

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
