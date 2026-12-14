<p align="center">
  <img src="assets/icon.svg" alt="Dark Corners of the Earth Launcher logo" width="128" height="128">
</p>

<h1 align="center">Dark Corners of the Earth Launcher</h1>

<p align="center">
  A launcher for Call of Cthulhu: Dark Corners of the Earth on Windows, macOS, and Linux.
</p>

<p align="center">
  <a href="https://github.com/coreydwillis/DCotE-Launcher/releases/latest"><img src="https://img.shields.io/github/v/release/coreydwillis/DCotE-Launcher?label=release" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-PolyForm%20Noncommercial-blue" alt="License: PolyForm Noncommercial 1.0.0"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20%7C%20macOS%2026%20%7C%20Linux-0078d4" alt="Platforms: Windows 10 and 11, macOS 26, and Linux">
  <img src="https://img.shields.io/badge/.NET%20Framework-4-512bd4" alt=".NET Framework 4">
</p>

<img width="1504" height="1187" alt="DCotELauncherDisplay" src="https://github.com/user-attachments/assets/cff38956-1db6-4aa6-a567-257c52a36ee5" />

## What Is the Launcher?

The launcher replaces the game's original launcher. It fixes the problems the PC version is known for, runs the game at your monitor's resolution, and adds controller and mod pack support. Uninstalling it restores the game's original files.

## Features

These are the features on Windows. The macOS and Linux versions have most of them. See [What's Different from Windows](platforms/README.md#whats-different-from-windows).

- **Fixes** - No crash on Alt+Tab, a default 60 FPS cap for game compatibility, and working brightness and screen flashes.
- **Display** - Your monitor's full resolution, with centered 4:3 menus and HUD on wide screens. Fullscreen, borderless, or windowed mode, field of view, VSync, and frame-rate caps from 30 to 240 FPS.
- **Graphics** - Anti-aliasing, texture filtering, Xbox lighting and brightness, film grain, and 4:3 videos.
- **ReShade** - Add your download of ReShade, and turn it on or off.
- **Mouse and Keyboard** - The same mouse look at any frame rate, and key bindings you can change before you play.
- **Controllers** - Xbox, DualShock 4, and DualSense controllers with a modern button layout.
- **Bodies After Death** - Choose how long bodies stay after a fight, from the game's own timing to never fading.
- **Cheats** - Optional gameplay cheats, unlocks, and developer options.
- **Mod Packs** - Two packs to try, and import for packs made with [DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods).

See [Using the Launcher](docs/launcher.md) for every page and setting.

## Requirements

For Windows:

- Windows 10 or 11
- The GOG or Steam release of the game. GOG 1.0(A) is the current in-game testing baseline.

## Install on Windows

1. Download `DCoTE_Launcher_<version>_Windows_Setup.exe` from [Releases](https://github.com/coreydwillis/DCotE-Launcher/releases/latest).
2. Run it.
3. Select **Install**.

Start the game from the **Dark Corners of the Earth Launcher** shortcut, or from GOG Galaxy. To update, run the new version's setup. To uninstall, use **Settings > Apps** in Windows.

## macOS

The macOS launcher runs the game natively on Apple silicon, with no Windows or Wine. It needs macOS 26 or later and GOG's offline backup installer.

1. Download `DCoTE_Launcher_<version>_macOS.dmg` from [Releases](https://github.com/coreydwillis/DCotE-Launcher/releases/latest), open it, and drag the app to **Applications**.
2. Open the app. macOS stops it the first time. Go to **System Settings > Privacy & Security** and click **Open Anyway**.
3. Drop the offline backup installer on the window, and click **Play**.

It has the fixes, options, mod packs, and languages of the Windows launcher, and its own graphics options. See [What's Different from Windows](platforms/README.md#whats-different-from-windows).

## Linux

The Linux version starts the GOG release without Wine, and has the settings, key bindings, and mod packs of the Windows launcher. It's new, and nobody has reported on it with the game yet. It needs a graphics card with Vulkan 1.3 and GOG's offline backup installer.

Download a file from [Releases](https://github.com/coreydwillis/DCotE-Launcher/releases/latest):

- **SteamOS and Bazzite** - `DCoTE_Launcher_<version>_SteamOS_Bazzite.flatpak`. See [Install on SteamOS or Bazzite](platforms/README.md#install-on-steamos-or-bazzite).
- **Other distributions** - `DCoTE_Launcher_<version>_Linux.tar.xz`. See [Install on Linux](platforms/README.md#install-on-linux).

## Documentation

- [Getting Started](docs/getting-started.md) - Install, update, and uninstall.
- [Using the Launcher](docs/launcher.md) - Every page and setting.
- [Controllers](docs/controller.md) - Supported controllers and the button layout.
- [Mods](docs/mods.md) - Play mod packs and make your own.
- [Troubleshooting](docs/troubleshooting.md) - Known issues, fixes, and how to report a problem.
- [Roadmap](docs/roadmap.md) - What works today and what's planned.
- [Fix Guides](docs/fixes/README.md) - How each fix was made, so you can add it to your own mod.

## Contributing

Bug reports, suggestions, and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## About AI

The launcher was written with the help of AI coding assistants, under the maintainer's direction and review. Mod packs are made by their own authors: the scripts, sounds, recordings, textures, and text in a pack are meant to be the author's own work. If you used AI to make any of your mod pack's content, please say so in its description.

## Credits

[Corey Willis](https://github.com/coreydwillis) maintains the launcher. It's based on the [CoC DCotE HD Patch](https://github.com/BockwurstWilly/CoC-DCotE-HD-Patch) by [BockwurstWilly](https://github.com/BockwurstWilly), and builds on work by:

- [cerwym](https://github.com/cerwym) - [CoCFix](https://github.com/cerwym/CoCFix)
- [ThirteenAG](https://github.com/ThirteenAG) - [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader)
- [sucklead](https://github.com/sucklead) - [DCoTETools](https://github.com/sucklead/DCoTETools), [DCoTEPatch](https://github.com/sucklead/DCoTEPatch), and [DCoTEHook](https://github.com/sucklead/DCoTEHook)
- The [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Call_of_Cthulhu:_Dark_Corners_of_the_Earth) community

See [CREDITS.md](CREDITS.md) for how each is used.

## License

You can use, modify, and share the launcher for noncommercial purposes under PolyForm Noncommercial 1.0.0. See the [short license notice](LICENSE), [full terms](payload/licenses/PolyForm-Noncommercial-1.0.0.txt), and [third-party notices](THIRD-PARTY.txt).

Call of Cthulhu: Dark Corners of the Earth is a trademark of its owners. This is a fan project. It isn't affiliated with them and contains no game files.
