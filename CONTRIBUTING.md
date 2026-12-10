# Contributing

How to report a bug, suggest a feature, or submit a change to the launcher.

## Report a Bug or Request a Feature

Search the [launcher issue tracker](https://github.com/coreydwillis/DCotE-Launcher/issues) first. Add useful reproduction details to an existing issue, or [open a new issue](https://github.com/coreydwillis/DCotE-Launcher/issues/new/choose) with the bug or feature template.

For a bug, include:

- The launcher version and your game version, both shown on the **About** page
- Your Windows version
- Steps to reproduce, what you expected, and what happened
- The resolution, display mode and relevant settings for a graphics or display issue
- `Engine\scripts\CoCHD.log`, if the problem happens in the game. See [Troubleshooting](docs/troubleshooting.md#turn-on-the-diagnostic-log).

Use launcher issues for setup, game fixes, or applying packs in the **Mods** tab. Use [DCoTE Mod Studio's issues](https://github.com/coreydwillis/DCoTE-mods/issues) for making mods or running `dcotemod`. If the problem spans both, link the related issue from the other repository.

## Submit a Pull Request

1. Fork the repository and create a branch from `main`.
2. Make your change. Keep each pull request to one topic.
3. Build and test it:

   ```powershell
   powershell -ExecutionPolicy Bypass -File build.ps1
   powershell -ExecutionPolicy Bypass -File tests\e2e.ps1 -GameCopy "<a copy of the game folder>"
   ```

4. If you changed how the launcher looks, check it in light and dark mode and update the screenshots with `tools\screenshots.ps1`.
5. Update `docs\` and `README.txt` if you changed a setting or page.
6. Open the pull request and fill in the template. Link the issue that it addresses.

Every pull request is reviewed before it's merged.

## Guidelines

- **No game content** - Don't commit game files, art, videos, sounds, scripts, or extracts from them. Short identifiers such as file names, offsets, and byte patterns are fine.
- **Licenses** - Only bring in code under a compatible license, and credit it in [CREDITS.md](CREDITS.md) and [THIRD-PARTY.txt](THIRD-PARTY.txt). Don't change the required notice in [LICENSE](LICENSE).
- **Windows look** - Build new screens from the controls in `src\common\Theme.cs` so they match the rest of the launcher.
- **Safe installs** - Back up anything the setup changes in the game folder, and restore it on uninstall. `tests\e2e.ps1` checks this.
- **Docs** - Keep sentences short. Use bold for buttons and pages. Don't use em or en dashes.

## Related Articles

- [Development](docs/development.md) - Build from source and the repository layout.
- [Roadmap](docs/roadmap.md) - What's planned next.
