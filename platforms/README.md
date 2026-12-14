# macOS and Linux Launchers

The Dark Corners of the Earth Launcher for macOS, and a preview of it for Linux. They use each system's own interface: SwiftUI
on macOS, and GTK 4 with libadwaita on Linux. The design follows the Windows launcher.

## What They Do

- **Find the game** - Search CrossOver, Whisky, Heroic, and Wine on macOS, and Wine prefixes, Heroic, Lutris, Bottles,
  and Steam on Linux. You can also choose the folder yourself.
- **Check the game** - Tell the tested GOG release apart from compatible and unknown versions, the same way the
  Windows setup does.
- **Change settings (macOS)** - The same pages, options, key bindings, and languages as on Windows. See
  [What's Different on macOS](#whats-different-on-macos).
- **Play (macOS)** - Start the game with
  [DCoTE Recomp for macOS](https://github.com/coreydwillis/DCotE-Recomp-macOS), which comes with the launcher. The
  first time, it sets up the game for your Mac.
- **Show the pages (Linux)** - An earlier set of the Windows launcher's settings. They can't be changed yet.
- **Mods** - On macOS, add mod packs, turn them on, and change their order. On Linux, list the game's mod packs with
  their details.

Playing, fixes, and mod packs on Linux come later. See the [Roadmap](../docs/roadmap.md#macos-and-linux).

## What's Different on macOS

The macOS version has the options and fixes of the Windows launcher, apart from these:

| Windows | macOS |
|---|---|
| MSAA | MetalFX and MTSR anti-aliasing and upscaling |
| ReShade and shader profiles | Not available. Ambient occlusion, global illumination, bloom, contact shadows, tone mapping, and HDR are built in |
| Surround sound | Stereo, or spatial audio for headphones |
| Borderless window | Full screen already works this way |
| Large memory, single core, and crash dumps | Not needed. The game is native code for Apple silicon |
| Czech dub | Not available yet |

Settings are saved right away, and apply the next time you start the game.

## Requirements

| System | Needs |
|---|---|
| macOS | macOS 26 or later, on Apple silicon. Building needs Xcode 26 or later, the .NET 9 SDK, and CMake, boost, and xz from Homebrew. The game must be the GOG release 1.0(A) |
| Linux | Python 3.10 or later, PyGObject, GTK 4.10 or later, and libadwaita 1.4 or later |

## Install on macOS

1. Download `DCoTE_Launcher_<version>_macOS.dmg` from the
   [latest release](https://github.com/coreydwillis/DCotE-Launcher/releases/latest), or build it yourself.
2. Open the disk image and drag the app to **Applications**.
3. The app isn't notarized. The first time, open it, then go to **System Settings > Privacy & Security** and click
   **Open Anyway**.

To build it:

```sh
platforms/macos/build.sh --dmg
```

The app and the disk image are in `platforms/macos/out`.

## Get the Game Files on a Mac

You need the **offline backup installer** from GOG. The **Download and Install Now** button gives you GOG Galaxy's
Windows installer, which can't install the game on a Mac.

1. Sign in to [GOG](https://www.gog.com/account) and open the game in your library.
2. Under **Download Offline Backup Game Installers**, download **Call of Cthulhu: Dark Corners of the Earth** 1.0(A),
   about 1.2 GB. You get a file named `setup_call_of_cthulhu_...exe`.
3. Open the launcher and drop the file on its window, or click **Choose Installer or Folder**. The launcher takes the
   game out of the installer without running it and puts it in the **DCoTE** folder in your **Games** folder.

If you have the GOG release installed on a Windows PC, you can copy its game folder to your Mac and drop that on the
window instead. The Steam release doesn't work on a Mac.

## Bring Saved Games from Windows

This hasn't been tested yet. Keep a copy of your saves.

1. On the PC, open **Documents > Bethesda > Call of Cthulhu**.
2. On the Mac, open the launcher's **Game** page and click **Show in Finder** next to **Saved games**.
3. Copy the saved games from the PC folder to the same place in the Mac folder.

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
| `macos/` | Swift package: `LauncherCore` (game search, version check, settings, mod packs), the app, its icon and its tests |
| `linux/` | Python package: `core` (no GTK) and `ui`, plus tests, the install script and the Flatpak manifest |
| `tools/` | `make_demo_game.py`, a stand-in game folder with no game files, for tests and screenshots. `sync_strings.py`, which copies the texts of the Windows launcher to `shared/` |

## Test

```sh
python3 -m unittest discover platforms/linux/tests
cd platforms/macos && swift test
```

Set `DCOTE_GAME` to a game folder to also check a real copy. Both apps take `--theme light|dark`,
`--demo <folder>` and `--snapshot <folder>` to save a picture of every page.

## Related

- [Roadmap](../docs/roadmap.md) - What's planned for macOS and Linux.
- [Development](../docs/development.md) - Build the Windows launcher.
