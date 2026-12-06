# macOS and Linux Launchers

Previews of the Dark Corners of the Earth Launcher for macOS and Linux. They use each system's own interface: SwiftUI
on macOS, and GTK 4 with libadwaita on Linux. The pages follow the Windows launcher's layout.

## What the Previews Do

- **Find the game** - Search CrossOver, Whisky, Heroic and Wine on macOS, and Wine prefixes, Heroic, Lutris, Bottles
  and Steam on Linux. You can also choose the folder yourself.
- **Check the game** - Tell the tested GOG release apart from compatible and unknown versions, the same way the
  Windows setup does.
- **Show the pages** - Graphics, Sound, Mouse and Keyboard, Controller and Game show the settings as they will look.
  They can't be changed yet.
- **Mods** - List the game's mod packs with their details.

Installing the fixes, changing settings and starting the game come later, once the decompilation and recompilation
work for the game has been evaluated. See the [Roadmap](../docs/roadmap.md#macos-and-linux).

## Requirements

| System | Needs |
|---|---|
| macOS | macOS 13 or later, on Apple silicon or Intel. Building needs Xcode 15 or later |
| Linux | Python 3.10 or later, PyGObject, GTK 4.10 or later, and libadwaita 1.4 or later |

## Install on macOS

1. Download `DCoTE_Launcher_<version>_macOS_preview.dmg` from the
   [macOS and Linux workflow](https://github.com/coreydwillis/DCotE-Launcher/actions/workflows/platforms.yml), or
   build it yourself.
2. Open the disk image and drag the app to **Applications**.
3. The app isn't notarized. The first time, Control-click it and select **Open**.

To build it:

```sh
platforms/macos/build.sh --dmg
```

The app and the disk image are in `platforms/macos/out`.

## Install on Linux

Install the packages for your distribution:

| Distribution | Command |
|---|---|
| Debian, Ubuntu | `sudo apt install python3-gi gir1.2-gtk-4.0 gir1.2-adw-1` |
| Fedora | `sudo dnf install python3-gobject gtk4 libadwaita` |
| Arch | `sudo pacman -S python-gobject gtk4 libadwaita` |

Then install the launcher for your user:

```sh
platforms/linux/install.sh
```

Start it from your app menu or with `dcote-launcher`. To remove it, run `platforms/linux/install.sh --uninstall`.

To build a Flatpak instead:

```sh
flatpak-builder --user --install --force-clean build-dir platforms/linux/flatpak/io.github.coreydwillis.DCoTELauncher.yml
```

## Folders

| Folder | Contents |
|---|---|
| `shared/` | Texts, game data and product details, used by both launchers |
| `macos/` | Swift package: `LauncherCore` (game search, version check, mod packs), the app and its tests |
| `linux/` | Python package: `core` (no GTK) and `ui`, plus tests, the install script and the Flatpak manifest |
| `tools/` | `make_demo_game.py`, a stand-in game folder with no game files, for tests and screenshots |

## Test

```sh
python3 -m unittest discover platforms/linux/tests
cd platforms/macos && swift test
```

Set `DCOTE_GAME` to a game folder to also check a real copy. Both apps take `--theme light|dark`,
`--demo <folder>` and `--snapshot <folder>` to save a picture of every page.

## Related Articles

- [Roadmap](../docs/roadmap.md) - What's planned for macOS and Linux.
- [Development](../docs/development.md) - Build the Windows launcher.
