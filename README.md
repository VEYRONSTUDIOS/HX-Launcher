# HX Launcher — Neon Library Edition

A redesigned Windows desktop gaming launcher based on the supplied Vault Launcher reference: midnight navy surfaces, electric blue/purple accents, a permanent navigation rail, search, a featured hero panel, quick filters, and a visual game library.

## What's included
- `HXLauncher`: WinForms desktop launcher with the new HX interface.
- `HXInstaller`: matching installer with destination selection, progress, and Desktop / Start Menu shortcuts.
- Automatic discovery of locally installed Steam games by scanning Steam library manifests.
- Steam game artwork loaded from Steam's public CDN when available; cards remain usable if artwork cannot load.
- Game launch buttons use the installed game's Steam App ID.
- Store button opens the Steam Store; Settings can rescan the Steam library.
- Existing installer payload packaging is handled by `Build-Windows.ps1`.

## Requirements
- Windows 10 or Windows 11, 64-bit
- .NET 8 SDK
- Steam installed for Steam library discovery and launching

## Build the complete installer
1. Extract the ZIP to a normal folder, for example `C:\Users\tyler\Downloads\HX-Launcher-Next`.
2. Open PowerShell and run:

```powershell
cd "$env:USERPROFILE\Downloads\HX-Launcher-Next"
Set-ExecutionPolicy -Scope Process Bypass -Force
.\Build-Windows.ps1
```

3. When the script reports `BUILD COMPLETE`, run:

```powershell
.\dist\HXInstaller.exe
```

Keep the `dist` folder together. It contains `HXInstaller.exe` and `LauncherPayload\HXLauncher.exe`.

## Notes
- The launcher displays games found in the user's local Steam libraries; it does not invent a sample game catalogue.
- Store, Premium, community, PS2/classic, downloads, and controller-studio entries are navigation placeholders until those services are implemented. Steam game discovery and launching are the working library features in this build.
- Steam artwork requires an internet connection. If artwork is unavailable, the card still shows the game name and remains launchable.
