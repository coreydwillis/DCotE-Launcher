# Development

> Build the launcher from source, run the tests, and find your way around the repository.

## Build From Source

You need:

- Windows 10 or 11, with Windows PowerShell 5.1
- Visual Studio 2022 Build Tools, or later, with **Desktop development with C++** (MSVC x86 and the C# compiler)
- .NET Framework 4.x, which is part of Windows
- A build of [DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods) (run its `build.ps1`). The build
  looks for it in `..\DCoTE-mods\dist`. If it's elsewhere, pass `-DCoTEMod <dist folder>`.

Then run:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

| Output | What it is |
|---|---|
| `out\DCotELauncher_Setup.exe` | The setup, with everything embedded |
| `out\obj\DCotELauncher.exe` | The launcher on its own |
| `out\release\` | The files for a release: the setup, named `DCoTE_Launcher_<version>_Windows_Setup.exe`, and its SHA-256 |

The version is in `src\common\Text.cs` (`Version.Text`), both `AssemblyInfo.cs` files, `src\asi\cochd.rc`, and two
strings in `src\asi\cochd.c`. The macOS and Linux launchers read theirs from `platforms\shared\product.json`.

`src\common\ModPacks.cs` and `MiniJson.cs` are copied from DCoTE Mod Studio's `src/shared`. Change them there and copy
them here, so the launcher and `dcotemod.exe` read mod packs the same way. `tests\shared_sources_test.ps1` compares them, and
runs on GitHub for every pull request.

## Releases

One release has the files for Windows, macOS, and Linux, each named `DCoTE_Launcher_<version>_<system>`. All of them are built on GitHub:

1. Change the version (see [Build From Source](#build-from-source)), add it to `README.txt` and the Linux `metainfo.xml`, and
   merge to `main`.
2. Open [**Actions > Release**](https://github.com/coreydwillis/DCotE-Launcher/actions/workflows/release.yml) and select
   **Run workflow**. It builds and tests every system, and makes a draft release with the files and their SHA-256.
3. Write the notes in the draft, then publish it.

The title is `v<version> · DCoTE Launcher`, so the version appears in the repository sidebar.

`platforms/dcotemod.commit` names the commit of DCoTE Mod Studio that `dcotemod` is built from, for every system. Change it
when a new Mod Studio release changes mod packs.

## Test

```powershell
# Install, update, and uninstall, then compare every file with the starting state
powershell -ExecutionPolicy Bypass -File tests\e2e.ps1 -GameCopy "<clean copy of the game folder>"
# PlayStation controller reports (no controller needed)
powershell -ExecutionPolicy Bypass -File tests\sony_parse_test.ps1
# Key bindings, subtitles, and the default settings (build first)
powershell -ExecutionPolicy Bypass -File tests\options_test.ps1
# Settings overlaps and load order (build first)
powershell -ExecutionPolicy Bypass -File tests\mod_overlap_test.ps1 -Game "<game folder>"
# ReShade, with made-up files (build first)
powershell -ExecutionPolicy Bypass -File tests\addons_test.ps1
powershell -ExecutionPolicy Bypass -File tests\czech_dub_test.ps1
# The KISS switch (build first)
powershell -ExecutionPolicy Bypass -File tests\simple_view_test.ps1 -GameCopy "<copy with the launcher's files>"
```

The copy needs at least `Engine`, `Development\pcvideo`, and `MainMenu` from a game without the launcher installed.

`tests\body_fade_test.c` checks the body timer and the cutscene crash guard. Build and run it from the **x86 Native Tools
Command Prompt**, after a build has created `out`:

```bat
cl /O1 /MT /D_CRT_SECURE_NO_WARNINGS tests\body_fade_test.c /Fo:out\ /Fe:out\body_fade_test.exe user32.lib
out\body_fade_test.exe
```

`tests\window_mode_test.c` checks Window mode, the 60 fps cap, and the controller's camera direction. It shows a window for
a moment:

```bat
cl /O1 /GS- /MT /D_CRT_SECURE_NO_WARNINGS tests\window_mode_test.c /Fo:out\ /Fe:out\window_mode_test.exe winmm.lib user32.lib shell32.lib setupapi.lib hid.lib
out\window_mode_test.exe
```

`tests\accessibility_test.c` checks the **Accessibility** settings on the game's own code. It reads `CoCMainWin32.exe` from your
copy of the game, and doesn't start it:

```bat
cl /O1 /GS- /MT /D_CRT_SECURE_NO_WARNINGS tests\accessibility_test.c /Fo:out\ /Fe:out\accessibility_test.exe winmm.lib user32.lib shell32.lib setupapi.lib hid.lib /link /BASE:0x20000000 /DYNAMICBASE:NO /FIXED
out\accessibility_test.exe "<game>\Engine\CoCMainWin32.exe"
```

`tests\game_fixes_test.c` checks settings XMLs, the script guards, and loading screens in the same way:

```bat
cl /O1 /GS- /MT /D_CRT_SECURE_NO_WARNINGS tests\game_fixes_test.c /Fo:out\ /Fe:out\game_fixes_test.exe winmm.lib user32.lib shell32.lib setupapi.lib hid.lib /link /BASE:0x20000000 /DYNAMICBASE:NO /FIXED
out\game_fixes_test.exe "<game>\Engine\CoCMainWin32.exe"
```

`tests\corona_render_test.c` draws the lamp glow with Direct3D 9 and checks its brightness and depth:

```bat
cl /O1 /MT /I src\asi tests\corona_render_test.c /Fo:out\ /Fe:out\corona_render_test.exe d3d9.lib user32.lib
out\corona_render_test.exe
```

`tests\weapon_switch_test.c` checks the **All weapons** script search against a script from your own copy of the game.

> [!WARNING]
> The in-game tests take over the mouse and keyboard. Run them only when the PC is free.

| Script | What it does |
|---|---|
| `tools\build-tools.ps1` | Builds the test helpers into `tools\bin` (once) |
| `tools\live\restart.ps1`, `toGame.ps1` | Starts the game and clicks into it |
| `tools\live\measure.ps1` | Feeds mouse counts and reads the turned angle from the log |
| `tools\live\alttab.ps1`, `gamma.ps1`, `grain.ps1` | Tests Alt+Tab, the gamma ramp, and film grain |
| `tools\fakepad\padsession.ps1 -Scenario speed\|direction`, `menunav.ps1` | Controller tests with a simulated controller. The test `xinput1_4.dll` is removed afterwards |

`CoCHD.asi` writes its measurements to `Engine\scripts\CoCHD.log` when `[Debug] Log=1` is set.

### Command-Line Switches

| Program | Switch | What it does |
|---|---|---|
| Launcher | `/snapshot=<folder>` | Saves a picture of every page as `launcher-<page>-<light\|dark>.png`, then exits |
| Launcher | `/pages=<page>,<page>` | With `/snapshot`, saves only these pages, such as `/pages=display,game` |
| Launcher | `/scrolled` | With `/snapshot`, scrolls each page to its end first |
| Launcher | `/kiss` | Opens with the KISS switch on |
| Setup | `/snapshot=<folder>` | Saves a picture of the window as `setup-<light\|dark>.png`, then exits |
| Launcher, setup | `/demo=<folder>` | Opens a clean copy of the game and shows it under a neutral path (screenshots) |
| Launcher, setup | `/theme=light\|dark` | Uses light or dark mode, whatever Windows is set to |
| Launcher, setup | `/lang=de\|en\|es\|fr\|ja\|cs` | Sets the language |
| Launcher | `/update-check` | Checks GitHub for a newer release on start, even if it was checked today |
| Launcher | `/keys=modern\|original` | Applies a key layout to the game's options without opening the window |
| Setup | `/install /silent /dir="<game folder>"` | Installs without a window. Add `/nodesktop`, `/nostartmenu`, `/nolaa` or `/intros` to change the options. An update keeps the Large Address Aware and intro video settings from the launcher unless you pass `/nolaa` or `/intros` |
| Setup | `/install /open /keepshortcuts /dir="<game folder>" /waitpid=<n>` | What the launcher runs to install an update: waits up to a minute for process `n` (the launcher) to close, keeps the shortcuts that are there and leaves out the ones the player removed, then opens the new launcher |
| Setup | `/uninstall /silent` | Uninstalls without a window |

Update the screenshots in `docs/images` when pages are added or change a lot. Build first, then run:

```powershell
powershell -ExecutionPolicy Bypass -File tools\screenshots.ps1
```

The pictures show default settings, no mod packs, and a neutral folder name. The windows open on screen for a few seconds
each.

## User Interface

The launcher and setup are WinForms on .NET Framework 4, styled after Microsoft's Fluent guidance for Windows 11 and
Windows 10. They follow the light, dark, and high contrast modes and the accent color in Windows.

- `src\common\Theme.cs` holds the colors, fonts, and controls.
- `src\common\Text.cs` holds the texts in every language. See [Languages](#languages).
- For a new page or setting, use the `Card`, `Toggle`, `ComboRow`, and `Slider` helpers in `LauncherForm.cs`.
- Layout is written at 96 DPI and scaled to the monitor.

## Languages

The launcher and setup are in German, English, Spanish, French, Japanese, and Czech. English is the reference. A text that
changes in one language has to change in all of them, in the same pull request.

Each text in `src\common\Text.cs` has one line per language, in the order of `T.Languages`:

```csharp
{ "btn_play", new[] {
    "Spielen",
    "Play",
    "Jugar",
    "Jouer",
    "プレイ" } },
```

Check the languages with:

```powershell
powershell -ExecutionPolicy Bypass -File tests\languages_test.ps1
```

It fails when a text is missing, empty, or still in English, when the placeholders differ, or when an English text changed
since `main` and a translation didn't. `build.ps1` and every pull request run it too.

- **No new translation needed** - If you only fix a typo in English, add `Translations-OK: <text name>` to the commit message.
- **Fix a translation** - Change only that language. The check allows it.
- **Add a language** - Add it to `T.Languages`, then add its line to every text in the same position. If Segoe UI doesn't have its script, add a font in `Theme.cs`, as for Japanese.

The macOS and Linux launchers have the same languages. `platforms\tools\sync_strings.py` copies the texts.

When you add a setting, also add it to `platforms\shared\windows_settings.json`: its name on macOS and Linux, or why it
isn't there. `platforms\tools\check_settings.py` compares the settings and their defaults.

## Repository Layout

| Path | Contents |
|---|---|
| `src/asi/` | `CoCHD.asi`, the fixes that run inside the game (C, x86) |
| `src/common/` | Shared by the launcher and setup: game detection, settings, key bindings, texts, theme, and mod packs |
| `src/launcher/` | `DCotELauncher.exe`, the launcher |
| `src/compat/` | `CoCDCoTELauncher.exe`, which opens the launcher from GOG Galaxy's **Settings** entry |
| `src/setup/` | `DCotELauncher_Setup.exe`, which installs, updates, and uninstalls |
| `assets/` | The icon |
| `platforms/` | The macOS and Linux launchers |
| `payload/` | The ASI loader, the default `CoCHD.ini`, and licenses |
| `tests/` | The end-to-end test and offline tests |
| `tools/` | In-game tests, the simulated controller, and the screenshot and icon scripts |
| `docs/` | This documentation and its screenshots |

Game files are **not** part of the repository. `reference/` and `out/` are in `.gitignore`.

The setup uses the `_DCoTELauncher` and `_DCoTELauncher_Backup` folders and the Apps entry `DCoTELauncher`, and
automatically migrates older `_HDPatch` / `_HDPatch_Backup` folders and `CoCDCotEHDPatch` entries on update. It removes
launcher and setup files left under earlier names.

## macOS and Linux

The macOS and Linux launchers are in `platforms/`. See [platforms/README.md](../platforms/README.md) to build, test, and
install them. The [macOS and Linux workflow](../.github/workflows/platforms.yml) builds and tests both on every pull
request that changes them, and the [Windows workflow](../.github/workflows/windows.yml) does the same for Windows.

## Related

- [Contributing](../CONTRIBUTING.md)
- [Technical Notes](technical-notes.md)
- [Roadmap](roadmap.md)
