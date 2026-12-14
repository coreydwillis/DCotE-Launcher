# Contributing

Thank you for helping to improve the launcher. This guide covers how to report a problem, suggest a feature, and submit a change.

## Choose the Right Repository

| Topic | Where to go |
|---|---|
| The launcher, its setup, the game fixes, or playing mod packs | [Launcher issues](https://github.com/coreydwillis/DCotE-Launcher/issues) |
| The code that runs the game on macOS and Linux | [Recomp issues](https://github.com/coreydwillis/DCotE-Recomp/issues) |
| Making mods, DCoTE Mod Studio, or `dcotemod` | [Mod Studio issues](https://github.com/coreydwillis/DCoTE-mods/issues) |

If a problem affects both, open one issue and link it from the other repository.

## Report a Bug

1. Check [Troubleshooting](docs/troubleshooting.md) for known issues and fixes.
2. Search the [open issues](https://github.com/coreydwillis/DCotE-Launcher/issues). If yours is there, add any new details to it.
3. Otherwise, [open a bug report](https://github.com/coreydwillis/DCotE-Launcher/issues/new?template=bug_report.yml).

The form asks for what happened, the steps to reproduce it, and your versions. For a crash, attach the newest report from `Engine\crashes` in the game folder. On macOS and Linux, attach `game.log` and `convert.log`. See [where they are](docs/troubleshooting.md#on-macos-and-linux).

## Suggest a Feature

Check the [Roadmap](docs/roadmap.md) and the open issues first, then [open a feature request](https://github.com/coreydwillis/DCotE-Launcher/issues/new?template=feature_request.yml). Describe the problem you want to solve, not only the solution.

## Submit a Pull Request

For a large change, open an issue first so the approach can be agreed before you start.

1. Fork the repository and create a branch from `main`.
2. Make your change. Keep each pull request to one topic.
3. Build and test it. See [Development](docs/development.md) for the tools you need.

   ```powershell
   powershell -ExecutionPolicy Bypass -File build.ps1
   powershell -ExecutionPolicy Bypass -File tests\e2e.ps1 -GameCopy "<clean copy of the game folder>"
   ```

   This is for Windows. For the macOS and Linux launchers, see [platforms/README.md](platforms/README.md#test).

   Use a copy of the game without the launcher installed. The test installs, updates, and uninstalls the launcher in that folder.

4. If you changed a page or setting, update `docs\` and `README.txt`, and check it in light and dark mode.
5. Open the pull request, fill in the template, and link the related issue.

The maintainer reviews every contributed pull request before it's merged.

## Project Rules

- **No game content** - Don't submit game files, art, video, sound, scripts, or extracts from them, in pull requests or issues. File names, offsets, and short byte patterns are fine.
- **Compatible licenses** - Only include code you wrote or code under a compatible license. Credit it in [CREDITS.md](CREDITS.md) and [THIRD-PARTY.txt](THIRD-PARTY.txt). Don't change the required notice in [LICENSE](LICENSE).
- **Fixes for every system** - Check whether a fix also applies to the other systems. The launcher has separate code for Windows (`src`), macOS, and Linux (`platforms`). The game fixes are in `src\asi` for Windows, and in [DCoTE Recomp](https://github.com/coreydwillis/DCotE-Recomp) for macOS and Linux. Fix them together and link the pull requests. If a fix is for one system only, say why in the pull request.
- **Safe installs** - Back up any game file the setup changes, and restore it on uninstall.
- **Languages in sync** - The launcher is in English, German, Spanish, French, Japanese, and Czech. When you add or change a text in `src\common\Text.cs`, do it in every language in the same pull request. See [Languages](docs/development.md#languages). A check on GitHub fails when one is missing or outdated.
- **Consistent design** - Build launcher pages from the controls in `src\common\Theme.cs`.
- **Documented fixes** - When you add or change a game fix, update its [fix guide](docs/fixes/README.md): the cause, addresses, original bytes, change, and how to check it.
- **Clear documentation** - Write short, plain sentences. Use bold for buttons and pages. Don't use em or en dashes.

## Related

- [Development](docs/development.md) - Build from source, run the tests, and find your way around the code.
- [Technical Notes](docs/technical-notes.md) - An overview of the launcher and its fixes.
- [Fix Guides](docs/fixes/README.md) - How each fix was made.
- [Roadmap](docs/roadmap.md) - What works today and what's planned.
