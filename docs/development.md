# Development

> Build the launcher from source, run the tests, and find your way around the repository.

## Build from source

**Before you begin**, install:

- Windows 10 or 11, with Windows PowerShell 5.1;
- Visual Studio 2022 Build Tools with **Desktop development with C++** (MSVC x86, for `CoCHD.asi`);
- .NET Framework 4.x, which is part of Windows (its `csc.exe` builds the C# 7.3 code);
- a build of [DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods) (its `build.ps1`), whose `dist` folder is
  bundled. It is found in `..\DCoTE-mods\dist`. Pass `-DCoTEMod <dist folder>` if it is elsewhere.

Then run:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

| Output | What it is |
|---|---|
| `out\DCotELauncher_Setup.exe` | One setup with everything embedded: launcher, fixes, guide and licenses |
| `out\obj\DCotELauncher.exe` | Windows launcher embedded in setup |
| `out\release\DCoTE_Launcher_<version>.zip` | The release package |

The version is in `src\common\Text.cs` (`Version.Text`), both `AssemblyInfo.cs` files and `src\asi\cochd.rc`.

`src\common\ModPacks.cs` and `MiniJson.cs` are copied from DCoTE Mod Studio's `src/shared`. Change them there and copy
them here, so the launcher and `dcotemod.exe` read mod packs the same way.

## Releases

Use `v<version> · DCoTE Launcher` for the GitHub release title so the version appears in the repository sidebar.

## Test

```powershell
# install, update (settings kept), uninstall, then a byte comparison with the starting state
powershell -ExecutionPolicy Bypass -File tests\e2e.ps1 -GameCopy "<copy: original Engine, Development\pcvideo>"
# PlayStation report parser, offline
powershell -ExecutionPolicy Bypass -File tests\sony_parse_test.ps1
```

> [!WARNING]
> The in-game tests take over the mouse and keyboard. Run them only when the PC is free.

| Script | What it does |
|---|---|
| `tools\build-tools.ps1` | Builds the test helpers into `tools\bin` (once) |
| `tools\live\restart.ps1`, `toGame.ps1` | Starts the game and clicks into it |
| `tools\live\measure.ps1` | Feeds mouse counts and reads the turned angle from the log |
| `tools\live\alttab.ps1`, `gamma.ps1`, `grain.ps1` | Tests Alt+Tab, the gamma ramp and film grain |
| `tools\fakepad\padsession.ps1 -Scenario speed\|direction`, `menunav.ps1` | Controller tests with a simulated pad. Its test `xinput1_4.dll` is removed afterwards |

`CoCHD.asi` writes its measurements to `Engine\scripts\CoCHD.log` when `[Debug] Log=1` is set.

### Command-line switches

| Program | Switch | What it does |
|---|---|---|
| Launcher | `/snapshot=<folder>` | Saves a picture of every page as `launcher-<page>-<light\|dark>.png`, then exits |
| Setup | `/snapshot=<folder>` | Saves a picture of the window as `setup-<light\|dark>.png`, then exits |
| Launcher, setup | `/demo=<folder>` | Opens a clean copy of the game and shows it under a neutral path (screenshots) |
| Launcher, setup | `/theme=light\|dark` | Uses light or dark mode, whatever Windows is set to |
| Launcher | `/lang=en\|de` | Sets the launcher's language |
| Launcher | `/update-check` | Checks GitHub for a newer release on start, even if it was checked today |
| Launcher | `/keys=modern\|original` | Applies a key layout to the game's options without opening the window |
| Setup | `/install /silent /dir="<game folder>"` | Installs without a window. Add `/nodesktop`, `/nostartmenu`, `/nolaa` or `/intros` to change the options. An update keeps the Large Address Aware and intro video settings from the launcher unless you pass `/nolaa` or `/intros` |
| Setup | `/uninstall /silent` | Uninstalls without a window |

To update the screenshots in `docs/images`, build, then run:

```powershell
powershell -ExecutionPolicy Bypass -File tools\screenshots.ps1
```

It takes every picture in light and dark mode from a clean copy of the game, made in `out\demo-game` and removed
afterwards. The copy has default settings but no mod packs, and the windows show it as
`C:\GOG Games\Call of Cthulhu - DCotE`, so the pictures carry no personal folders or mods. The launcher and setup open
it with `/demo=<folder>`, which is meant only for screenshots.

## User interface

The launcher and setup are WinForms on .NET Framework 4, styled after Microsoft's Fluent guidance for Windows 11 and
Windows 10. `src\common\Theme.cs` holds the design tokens and the custom-drawn controls.

- **Light, dark and high contrast** come from the Windows settings, and the windows change with them while open.
- **The accent color** is read from Windows and used for the main button, switches, selection and links.
- **On Windows 11**, the windows use Segoe UI Variable, Segoe Fluent Icons, rounded corners and a themed title bar.
  **On Windows 10**, they use Segoe UI, Segoe MDL2 Assets and square corners.
- **Layout** is written at 96 DPI and scaled to the monitor's DPI.

When you add a page or setting, use the `Card`, `Toggle`, `ComboRow` and `Slider` helpers in `LauncherForm.cs` so it
matches the rest.

## Repository layout

| Path | Contents |
|---|---|
| `src/asi/` | `CoCHD.asi`: resolution, fullscreen, frame rate, mouse, controller, gamma, film grain and the `mods` folder (C, MSVC x86). `sony_pad.h` reads DualShock 4 and DualSense reports |
| `src/common/` | Shared by the launcher and setup: game detection, settings, key bindings, texts (English and German), theme, mod packs |
| `src/launcher/` | `DCotELauncher.exe`, the launcher |
| `src/compat/` | GOG Settings forwarder shipped as `CoCDCoTELauncher.exe` |
| `src/setup/` | `DCotELauncher_Setup.exe` for install, update and uninstall |
| `src/res/` | Logos |
| `payload/` | Third-party files for the game folder (unchanged) and their licenses |
| `tests/` | The end-to-end test and the PlayStation parser test |
| `tools/` | In-game tests and the simulated pad |
| `docs/` | This documentation and its screenshots |

Game files are **not** part of the repository. `reference/` and `out/` are in `.gitignore`.

The setup uses the existing `_HDPatch` and `_HDPatch_Backup` folders and the Apps entry `CoCDCotEHDPatch`
to update older installs. Setup migrates the saved uninstaller from either `CoCHD_Setup.exe` or
`CoCLauncher_Setup.exe` to `DCotELauncher_Setup.exe` and removes the previous `CoCLauncher.exe` when present.

## macOS and Linux

The macOS and Linux previews are in `platforms/`. See [platforms/README.md](../platforms/README.md) to build, test and
install them. The [macOS and Linux workflow](../.github/workflows/platforms.yml) builds and tests both on every pull
request that changes them.

## Related

- [Contributing](../CONTRIBUTING.md)
- [Technical notes](technical-notes.md)
- [Roadmap](roadmap.md)
