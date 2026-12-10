# Getting started

> Install the launcher, keep it up to date, and remove it again.

## Before you begin

- Windows 10 or 11.
- The GOG release of Call of Cthulhu: Dark Corners of the Earth. The launcher is tested with 1.0(A)
  (`CoCMainWin32.exe` SHA1 `84AD74871D8F1BCB3B647271E08963C7B24B48A6`). Other builds are checked when you install, and
  the setup tells you if one is not supported.

## Install

1. Download `DCoTE_Launcher_<version>.zip` from
   [Releases](https://github.com/coreydwillis/DCotE-Launcher/releases) and unzip it.
2. Run `DCotELauncher_Setup.exe`. It finds the game through GOG's registry entry. If it does not, select **Browse** and pick
   the game folder, the one that contains `Engine`.
3. Check the result under the folder. A green message means a tested version.
4. Choose your options:

   | Option | What it does |
   |---|---|
   | **Desktop shortcut** | Adds **Dark Corners of the Earth Launcher** to the desktop |
   | **Start menu entries** | Adds the launcher and its uninstaller to the Start menu |

5. Select **Install**.

A new install turns on **Large Address Aware** under [Compatibility](launcher.md#compatibility) and skips the copyright
notice and Bethesda logo under [Game](launcher.md#game).

![The setup window](images/setup-light.png)

Start the game from the new shortcut or from GOG Galaxy as usual. Galaxy's **Settings** entry opens
`DCotELauncher.exe` through a forwarder at the original game launcher path. The fixes are active however you start the game.

## Update

Run the new version's `DCotELauncher_Setup.exe` and select **Update**. Your settings, key bindings and mod packs are kept, and
the existing backup of the original files stays as it is.

If you used **Verify / Repair** in GOG Galaxy, it restores the original launcher and exe. Run the setup again to put
the launcher back.

## Uninstall

Use any of these:

- **Settings > Apps > Installed apps** in Windows (**Apps & Features** on Windows 10);
- **Uninstall Dark Corners of the Earth Launcher** in the Start menu;
- **About > Uninstall** in the launcher;
- **Uninstall** in the setup window.

Every original file comes back from the backup. Your saved games and settings are kept.

## What the setup changes

| Where | Change |
|---|---|
| `Engine\dinput8.dll` | ThirteenAG's Ultimate ASI Loader, which loads the fixes |
| `Engine\scripts\` | `CoCHD.asi` and its settings file |
| `Engine\DCotELauncher.exe` | The launcher used by new shortcuts |
| `Engine\CoCDCoTELauncher.exe` | The GOG Settings forwarder. Setup backs up the original and restores it on uninstall |
| `Engine\CoCMainWin32.exe` | Only the Large Address Aware bit, while it's on. The original is backed up |
| `Development\pcvideo\` | Skipped intro videos move to the backup until you play them again |
| `_HDPatch\` | `DCotELauncher_Setup.exe` for uninstalling, this guide, licenses and `dcotemod.exe` |
| `_HDPatch_Backup\` | The original files |
| `mods\ModPacks\` | Mod packs you add or export from DCoTE Mod Studio |
| Registry | The game's own display settings, the same values the original launcher writes, and the Apps entry |

The folder names `_HDPatch` and `_HDPatch_Backup` come from the original HD Patch and are kept so updates from it
work.

## Related

- [Using the launcher](launcher.md)
- [Troubleshooting](troubleshooting.md)
- [Technical notes](technical-notes.md)
