<p align="center">
  <img src="assets/icon.svg" alt="Dark Corners of the Earth Launcher logo" width="128" height="128">
</p>

<h1 align="center">Dark Corners of the Earth Launcher</h1>

<p align="center">
  A launcher and fix pack for Call of Cthulhu: Dark Corners of the Earth on Windows 10 and 11.
</p>

<p align="center">
  <a href="https://github.com/coreydwillis/DCotE-Launcher/releases/latest"><img src="https://img.shields.io/github/v/release/coreydwillis/DCotE-Launcher?label=release" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-PolyForm%20Noncommercial-blue" alt="License: PolyForm Noncommercial 1.0.0"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078d4" alt="Platform: Windows 10 and 11">
  <img src="https://img.shields.io/badge/.NET%20Framework-4-512bd4" alt=".NET Framework 4">
</p>

<img width="1504" height="1187" alt="DCotELauncherDisplay" src="https://github.com/user-attachments/assets/cff38956-1db6-4aa6-a567-257c52a36ee5" />


## What Is the Launcher?

The launcher replaces the game's original launcher. It fixes the problems the PC version is known for, runs the game at your monitor's resolution, and adds controller and mod pack support. Uninstalling it puts the game folder back exactly as it was.

### Feature spotlight — Bodies After Death

Keep bodies visible after a fight. **Game > Bodies After Death** gives combat and scripted deaths **five minutes**
by default. Choose **Stay 1 Minute** for a shorter wait, **Stay 15 Minutes** for longer scenes, **Never Fade** to keep
supported bodies until the level unloads, or **Game Original** for the original timing.

[Bodies After Death guide](docs/launcher.md#bodies-after-death)

The launcher includes:

- **Fixes** - No crash on Alt+Tab, a 60 fps cap that avoids the stairs and bookcase bugs, and working brightness and screen flashes.
- **HD Resolution** - Runs at your monitor's resolution, with centered 4:3 HUD/text mapping and a corrected camera aspect ratio.
- **Display** - Resolution, fullscreen or windowed mode, field of view, and VSync.
- **Graphics** - MSAA, texture filtering, Xbox lighting and brightness, film grain, and 4:3 video options.
- **Compatibility** - Large Address Aware and an optional single CPU core workaround.
- **Mouse and Keyboard** - Smooth mouse look at any frame rate and key bindings you can change before you play.
- **Controllers** - Xbox, DualShock 4, and DualSense controllers with the original Xbox layout.
- **Cheats** - Optional DCoTEPatch and CoCFix gameplay cheats, unlocks, and developer options for the GOG game.
- **Mod Packs** - Import and play packs made with [DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods).

The launcher matches your Windows settings, including light or dark mode and your accent color.

## Requirements

- Windows 10 or 11
- The GOG release of the game. The launcher is tested with version 1.0(A).

## Install

1. Download the latest `DCoTE_Launcher_<version>.zip` from [Releases](../../releases).
2. Unzip it and run `DCotELauncher_Setup.exe`.
3. Select **Install**.

Start the game from the **Dark Corners of the Earth Launcher** shortcut, or from GOG Galaxy. To update, run the new version's setup. To uninstall, use **Settings > Apps** in Windows.

## Documentation

- [Getting Started](docs/getting-started.md) - Install, update, and uninstall.
- [Using the Launcher](docs/launcher.md) - Every page and setting.
- [Controllers](docs/controller.md) - Supported controllers and the button layout.
- [Cheats](#cheats) - Enable cheats and learn when they take effect.
- [Mods](docs/mods.md) - Play mod packs and make your own.
- [Troubleshooting](docs/troubleshooting.md) - Known game bugs and fixes.
- [Roadmap](docs/roadmap.md) - What's planned, including macOS and Linux.

## macOS and Linux

Versions of the launcher for macOS and Linux are in development. They can find your game and show its mod packs today. Installing the fixes and starting the game will come later. See the [Roadmap](docs/roadmap.md).

## Contributing

Bug reports and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## About AI

The launcher was written with the help of AI coding assistants, under the maintainer's direction and review. Mod packs are made by their own authors: the scripts, sounds, recordings, textures, and text in a pack are meant to be the author's own work. If you used AI to make any of your mod pack's content, please say so in its description.

## Credits

[Corey Willis](https://github.com/coreydwillis) maintains the launcher. It builds on BockwurstWilly’s [CoC DCotE HD Patch](https://github.com/BockwurstWilly/CoC-DCotE-HD-Patch) and work by cerwym, ThirteenAG, sucklead, and the PCGamingWiki community. See [CREDITS.md](CREDITS.md) for details.

## Cheats

Open **Cheats** in the launcher. Every option starts off. Select the ones you want, then click **Apply** or **Play** and start a fresh game session. Fly mode and the start-map picker are intended for a new game. Use the debug menu (F1) to turn fly mode off during play.

- **Gameplay** offers god mode, infinite ammo, weapons and ammo at level start, and more time in the air-filled tunnels.
- **Unlocks** includes difficulty levels, the cinematics gallery, bonus content, and the extended ending. For difficulty levels and cinematics, start a new game once and return to the main menu. The game may keep unlocks in your profile after you turn the cheats off.
- **Cutscenes** can hide the film grain and letterbox overlay in in-engine scenes.
- **Developer options** enables the debug menu, developer continue, fly mode, reach arm, and the new-game map picker.

The launcher applies these cheats in memory on the supported GOG build. If a mod replaces a level’s script archive, its version takes priority and the script cheats are skipped for that level. Intro and legal video controls remain on **Game**. The general film grain setting is under **Graphics**.

## License

You can use, modify, and share the launcher for noncommercial purposes under PolyForm Noncommercial 1.0.0. See the [short license notice](LICENSE), [full terms](payload/licenses/PolyForm-Noncommercial-1.0.0.txt), and [third-party notices](THIRD-PARTY.txt).

Call of Cthulhu: Dark Corners of the Earth is a trademark of its owners. This is a fan project. It isn't affiliated with them and contains no game files.
