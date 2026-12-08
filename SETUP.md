# Setting up Limit Testing

## Mac requirements

- macOS 14 Sonoma or later
- Xcode 15 or later, or the Xcode Command Line Tools with Swift 5.9 or later (`xcode-select --install`)
- Claude Code, signed in with your Claude subscription account. The app reads that sign-in to fetch your usage.

## Build and install on Mac

```bash
cd LimitTesting
chmod +x build.sh
./build.sh
open "build/Limit Testing.app"
```

To keep it, drag `build/Limit Testing.app` into `/Applications`.

To build a universal (Apple silicon and Intel) app, which needs full Xcode:

```bash
UNIVERSAL=1 ./build.sh
```

To sign with your own Developer ID instead of an ad-hoc signature:

```bash
SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)" ./build.sh
```

You can also open the folder in Xcode (File > Open, select `Package.swift`) and run the `LimitTesting` scheme. The version label reads `dev` when run this way.

## First launch

1. If you haven't already, run `claude` in Terminal and sign in with your Claude account.
2. Open Limit Testing. macOS asks whether it may use the "Claude Code-credentials" item in your keychain. Enter your login password and choose Always Allow.
3. The robot appears in your menu bar. Click it to see your usage.

An ad-hoc signed build counts as a new app each time you rebuild it, so macOS asks for keychain access again after each rebuild. Signing with a Developer ID avoids this.

To open it at login: System Settings > General > Login Items > click + and choose Limit Testing.

## How it gets your usage

- Usage and plan come from the same account endpoints the Claude apps use (`api.anthropic.com/api/oauth/usage` and `/api/oauth/profile`). They aren't a documented public API, so a change on Anthropic's side can break the app until it's updated.
- Your sign-in token is read from your keychain (or `~/.claude/.credentials.json` if present) and is sent only to `api.anthropic.com`. The app stores nothing else.
- Usage refreshes every 5 minutes, when you open the menu if the data is over a minute old, and when you click the refresh label (or press Command-R). Refreshing stops while your Mac sleeps. Plan details are cached for 6 hours.

## Renewal date

The app looks for a renewal or billing-period date in your account profile. If it finds only the subscription start date, it estimates a monthly renewal. If it finds neither, the renewal card is hidden.

To set the renewal day yourself, for example the 19th of each month:

```bash
defaults write app.limittesting.mac renewalDay -int 19
```

To go back to automatic:

```bash
defaults delete app.limittesting.mac renewalDay
```

Then click refresh in the menu.

## Windows

The Windows version lives in `windows/`. It shows the same information in a Windows 11 style panel that opens upward from the robot in the notification area, with Current session and This week side by side. The panel follows your taskbar's light or dark setting.

### Requirements

- Windows 10 (1809) or later; Windows 11 adds rounded corners
- The .NET 8 SDK to build (`winget install Microsoft.DotNet.SDK.8`)
- The .NET 8 Desktop Runtime to run it, unless you build it self-contained
- Claude Code, signed in on this PC (`claude`). The app reads `%USERPROFILE%\.claude\.credentials.json`.

### Build and run

In PowerShell:

```powershell
cd LimitTesting\windows
.\build.ps1
..\build\windows\LimitTesting.exe
```

To build an exe that runs without .NET installed (larger file): `.\build.ps1 -SelfContained`. If PowerShell blocks the script, run `Set-ExecutionPolicy -Scope Process Bypass` first.

### Using it on Windows

- Left-click to open or close the panel. Press Esc or click elsewhere to close it. Ctrl+R refreshes.
- Right-click for Open, Refresh now, Start with Windows and Exit.
- If the robot is hidden, click the arrow in the notification area and drag it onto the taskbar.

To set the renewal day yourself on Windows:

```powershell
reg add HKCU\Software\LimitTesting /v RenewalDay /t REG_DWORD /d 19 /f
```

To go back to automatic: `reg delete HKCU\Software\LimitTesting /v RenewalDay /f`

## Troubleshooting

- **"Sign in to Claude Code"**: run `claude` in a terminal and sign in, then click Try again.
- **"Your Claude Code sign-in expired"**: Claude Code renews its sign-in when you use it. Run `claude` once, then refresh.
- **The robot is hidden on the Mac**: on a crowded menu bar, macOS hides items that don't fit. Hold Command and drag other icons out to make room.

## Menu bar icon files

`Assets/MenuBarIcon/` holds the robot as SVG, PDF and PNG (1x, 2x, 3x), drawn in black on an 18-point grid for use as a macOS template image. The app draws the same icon in code, so these files are for reuse elsewhere.
