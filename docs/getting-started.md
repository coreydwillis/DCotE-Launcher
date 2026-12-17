# Getting Started

> Install the launcher on Windows, keep it up to date, and remove it again.

On a Mac or a Linux PC, see [macOS and Linux Launchers](../platforms/README.md).

## Before You Begin

- Windows 10 or 11
- The GOG or Steam release of Call of Cthulhu: Dark Corners of the Earth. The GOG in-game test baseline is 1.0(A)
  (`CoCMainWin32.exe` SHA1 `84AD74871D8F1BCB3B647271E08963C7B24B48A6`). The setup checks
  other builds and tells you if one isn't supported.

### Steam and GOG

The launcher recognizes both 1.0(A) editions and shows an edition selector when both are installed. For Steam, use **Play** in the launcher or start the game through Steam so Steam can initialize the game. The launcher activates its fixes after the game code is available in memory.

| Edition | Verification |
|---|---|
| GOG 1.0(A) | Detected and tested in-game |
| Steam 1.0(A) | Detected on Windows. In-game checks for graphics, mods, audio, and input are tracked in [#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54) |
| Retail, and the Windows launcher in Proton or Wine | Compatibility checks are tracked in [#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54) |

## Install

1. Download `DCoTE_Launcher_<version>_Windows_Setup.exe` from
   [Releases](https://github.com/coreydwillis/DCotE-Launcher/releases/latest).
2. Run it. It looks for GOG and Steam installs. To pick a folder manually, select **Browse** and pick
   the folder that contains `Engine`.
3. Check the message under the folder. It says whether your version is tested, compatible but untested, or unsupported.
4. Choose your options:

   | Option | What it does |
   |---|---|
   | **Desktop shortcut** | Adds **Dark Corners of the Earth Launcher** to the desktop |
   | **Start menu entries** | Adds the launcher and its uninstaller to the Start menu |

5. Select **Install**.

A new install turns on **Large Address Aware** under [Compatibility](launcher.md#compatibility) and skips the copyright
notice and Bethesda logo under [Game](launcher.md#game).

![The setup window](images/setup-light.png)

Start the game from the new shortcut, or from GOG Galaxy as usual. The fixes work either way. Galaxy's **Settings** entry
opens the new launcher.

## Update

Run the new version's `DCoTE_Launcher_<version>_Windows_Setup.exe` and select **Update**. Your settings, key bindings, mod packs, and
the backup of the original files are kept.

GOG Galaxy's **Verify / Repair** restores the original launcher and exe. Run the setup again to put the launcher back.

## Uninstall

Use any of these:

- **Settings > Apps > Installed apps** in Windows (**Apps & features** on Windows 10)
- **Uninstall Dark Corners of the Earth Launcher** in the Start menu
- **Settings > Uninstall** in the launcher
- **Uninstall** in the setup window

The original files come back from the backup, and changes from mod packs are removed. Your saved games, key bindings, and
the packs in `mods\ModPacks` are kept. The launcher's own settings and the ReShade files it added are
removed. Your downloads stay where they are.

## What the Setup Changes

| Where | Change |
|---|---|
| `Engine\dinput8.dll` | [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) by [ThirteenAG](https://github.com/ThirteenAG), which loads the fixes |
| `Engine\scripts\` | `CoCHD.asi` and its settings file |
| `Engine\DCotELauncher.exe` | The launcher |
| `Engine\CoCDCoTELauncher.exe` | Opens the launcher from GOG Galaxy's **Settings** entry. The original is backed up |
| `Engine\CoCMainWin32.exe` | Only the Large Address Aware bit, while it's on. The original is backed up |
| `Development\pcvideo\` | Skipped intro videos move to the backup until you play them again |
| `_DCoTELauncher\` | The uninstaller, the readme, licenses, and `dcotemod.exe` |
| `_DCoTELauncher_Backup\` | The original files |
| Registry | The game's own settings (display, subtitles, and language), and the entry in **Settings > Apps** |

Older installs using `_HDPatch` and `_HDPatch_Backup` are moved to `_DCoTELauncher` and `_DCoTELauncher_Backup` automatically on update.

## Related

- [Using the Launcher](launcher.md)
- [Troubleshooting](troubleshooting.md)
- [Technical Notes](technical-notes.md)
