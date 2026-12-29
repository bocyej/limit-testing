# Setting up Limit Testing

## Mac requirements

- macOS 14 Sonoma or later
- Xcode 15 or later, or the Xcode Command Line Tools with Swift 5.9 or later (`xcode-select --install`)
- At least one supported tool, signed in (see Signing in below)

## Build and install on Mac

```bash
cd limit_testing
chmod +x build.sh
./build.sh
open build/LimitTesting-2.1.3.dmg
```

The build makes `build/Limit Testing.app` and a disk image, `build/LimitTesting-<version>.dmg`. The disk image holds the app, a shortcut to Applications and `Uninstall.command`.

The build downloads the Space Mono font from the Google Fonts repository the first time. Without an internet connection the app uses the system monospaced font instead.

To install, open the disk image and drag Limit Testing onto Applications. To open it at login: System Settings > General > Login Items > click + and choose Limit Testing.

For a universal (Apple silicon and Intel) build, which needs full Xcode:

```bash
UNIVERSAL=1 ./build.sh
```

To sign with your Developer ID instead of an ad-hoc signature:

```bash
SIGN_IDENTITY="Developer ID Application: Your Name (TEAMID)" ./build.sh
```

## Windows

The Windows version lives in `windows/`, but it also needs the `VERSION` file at the top of the project. Copy the whole `limit_testing` folder to the PC, not just `windows`. If `VERSION` is missing, the build uses the version written in `windows/LimitTesting.Windows.csproj` and says so.

### Requirements

- Windows 10 (1809) or later; Windows 11 adds rounded corners
- The .NET 8 SDK to build (`winget install Microsoft.DotNet.SDK.8`)
- The .NET 8 Desktop Runtime to run it, unless you build it self-contained

### Build and run

In PowerShell:

```powershell
cd limit_testing\windows
.\build.ps1
..\build\windows\LimitTesting-2.1.3.exe
```

The build puts `LimitTesting-<version>.exe`, `Uninstall.cmd` and `Uninstall.ps1` in `build\windows`. You can move that folder anywhere.

To build an exe that runs without .NET installed (larger file): `.\build.ps1 -SelfContained`. If PowerShell blocks the script, run `Set-ExecutionPolicy -Scope Process Bypass` first.

If the robot is hidden, click the arrow in the notification area and drag it onto the taskbar.

## Uninstall

The uninstall scripts ask before removing anything. They remove the app, its settings and its open-at-login entry, and leave your Claude, ChatGPT, Gemini and Copilot sign-ins alone.

- Mac: double-click `Uninstall.command` in the disk image, or run `Resources/Uninstall.command`. Remove Limit Testing from Login Items yourself if you added it.
- Windows: double-click `Uninstall.cmd` next to the exe.

## Signing in

Limit Testing has no sign-in of its own. It reads the sign-in each tool already saved on your computer:

| Service | Sign in with | Mac | Windows |
|---|---|---|---|
| Claude | `claude`, with your Claude account | Keychain item "Claude Code-credentials", or `~/.claude/.credentials.json` | `%USERPROFILE%\.claude\.credentials.json` |
| ChatGPT | `codex`, choosing Sign in with ChatGPT | `~/.codex/auth.json` | `%USERPROFILE%\.codex\auth.json` |
| Gemini | `gemini`, choosing Login with Google | `~/.gemini/oauth_creds.json` | `%USERPROFILE%\.gemini\oauth_creds.json` |
| Copilot | Copilot in your editor, or `gh auth login` | `~/.config/github-copilot/`, or `gh auth token` | `%LOCALAPPDATA%\github-copilot\`, or `gh auth token` |

On the Mac, the app reads the "Claude Code-credentials" keychain item through Apple's `security` tool, the same way Claude Code saves it, so macOS normally doesn't ask. If it does ask about `security`, choose Always Allow once; that answer stays even after you rebuild Limit Testing.

Gemini sign-ins expire after about an hour. The app renews them in memory using the installed Gemini CLI and never writes to its files.

## Claude renewal date

The app reads the renewal date from your Claude account when it's available. If it only finds when your subscription started, it estimates a monthly renewal and marks it "(est.)". To set the renewal day yourself, for example the 19th:

Mac:

```bash
defaults write dev.bocyej.limittesting renewalDay -int 19
defaults delete dev.bocyej.limittesting renewalDay
```

Windows:

```powershell
reg add HKCU\Software\LimitTesting /v RenewalDay /t REG_DWORD /d 19 /f
reg delete HKCU\Software\LimitTesting /v RenewalDay /f
```

The first command sets the day; the second goes back to automatic.

## Privacy

Each sign-in is sent only to its own service: `api.anthropic.com`, `chatgpt.com`, Google (`cloudcode-pa.googleapis.com`, `oauth2.googleapis.com`) and `api.github.com`. Nothing is stored except your last selected tab, your theme, the optional renewal day and, on Windows, the Start with Windows choice.

## Theme

The switch at the bottom of the panel picks Light (left), Auto (middle) or Dark (right). Auto is the default and follows your Mac's or Windows' light or dark setting. Your choice is remembered.

## Good to know

The usage numbers come from the same private endpoints the official tools use. They aren't documented public APIs, so a change on a service's side can break its tab until the app is updated. The other tabs keep working.

## Troubleshooting

- **"No AI tools found"**: sign in to one of the tools above, then click Check again.
- **"Sign-in expired"**: run that tool once in a terminal, then refresh.
- **"Usage not reported"**: you're signed in, but the service didn't return usage numbers. Open it on the web to check.
- **The robot is hidden on the Mac**: on a crowded menu bar, macOS hides items that don't fit. Hold Command and drag other icons out to make room.

## Icon files

`Assets/MenuBarIcon/` holds the robot as SVG, PDF and PNG (1x, 2x, 3x), drawn in black on an 18-point grid. The apps draw the same icon in code, so these files are for reuse elsewhere.

## Fonts

Space Mono is by Colophon Foundry, licensed under the SIL Open Font License 1.1. The license is bundled with the font inside the app.
