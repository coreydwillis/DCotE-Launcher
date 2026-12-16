# macOS and Linux Launchers

The Dark Corners of the Earth Launcher for macOS and Linux. They use each system's own interface: SwiftUI on macOS, and GTK 4 with libadwaita on Linux. The design follows the Windows launcher.

## What They Do

- **Find the game** - Search CrossOver, Whisky, Heroic, and Wine on macOS, and Wine prefixes, Heroic, Lutris, Bottles,
  and Steam on Linux. You can also choose the folder yourself.
- **Check the game** - Tell the tested GOG release apart from compatible and unknown versions, the same way the
  Windows setup does.
- **Change settings** - The same pages, options, key bindings, and languages as on Windows. See
  [What's Different from Windows](#whats-different-from-windows).
- **Play** - Start the game with [DCoTE Recomp](https://github.com/coreydwillis/DCotE-Recomp), which comes with
  the launcher. The first time, it sets up the game for your computer. Wine isn't needed.
- **Mods** - Add mod packs, turn them on, and change their order. The two packs of the Windows launcher come with it.

The game has been played with both: on macOS 26, and on Bazzite with the Flatpak. A Steam Deck and the download for other
distributions haven't been tested yet. See the [Roadmap](../docs/roadmap.md#macos-and-linux).

## What's Different from Windows

The macOS and Linux versions have the options and fixes of the Windows launcher, apart from these:

| Windows | macOS | Linux |
|---|---|---|
| MSAA | MetalFX and MTSR anti-aliasing and upscaling | MSAA |
| ReShade and shader profiles | Not available. Ambient occlusion, global illumination, bloom, contact shadows, tone mapping, and HDR are built in | Not available |
| 5.1 surround, or stereo for headphones | 5.1 surround, or spatial audio for headphones | 5.1 surround, or spatial audio for headphones |
| Borderless window | Full screen already works this way | Full screen already works this way |
| Large memory, single core, and crash dumps | Not needed. The game is native code for Apple silicon | Not needed. The game is native 64-bit code |

Settings are saved right away, and apply the next time you start the game.

## Requirements

| System | Needs |
|---|---|
| macOS | macOS 26 or later, on Apple silicon. Building needs Xcode 26 or later, the .NET 9 SDK, and CMake, boost, and xz from Homebrew. The game must be the GOG release 1.0(A) |
| Linux | A 64-bit Intel or AMD processor, a graphics card with Vulkan 1.3, glibc 2.39, Python 3.10, PyGObject, GTK 4.14, and libadwaita 1.5, or later versions. Ubuntu 24.04 and Fedora 40 have them. The Flatpak needs only the processor and the graphics card. The game must be the GOG release 1.0(A) |

## Install on macOS

1. Download `DCoTE_Launcher_<version>_macOS.dmg` from the
   [latest release](https://github.com/coreydwillis/DCotE-Launcher/releases/latest), or build it yourself.
2. Open the disk image and drag the app to **Applications**.
3. The app isn't notarized. The first time, open it, then go to **System Settings > Privacy & Security** and click
   **Open Anyway**.

### Update on macOS

When a new version is out, the launcher asks whether to install it (at most once a day, or with **Check now** in
Settings). **Install and restart** downloads the disk image from the release, checks it against the SHA-256 that GitHub
lists for it, puts the new app in place of the old one, and opens it. You don't approve it in Privacy & Security again,
because the launcher downloads the file itself. If the new version doesn't start, the launcher puts the old one back
and says so.

This works when the app is in a folder you can change, such as **Applications**. From the disk image, or from where it
was downloaded, it asks you to move it to Applications first. You can always update by hand instead: download the new
disk image and drag the app to Applications again. Test builds of one system (tags such as `v0.6.9-macos.17`) aren't
offered as updates.

To build it:

```sh
platforms/macos/build.sh --dmg
```

The app and the disk image are in `platforms/macos/out`.

<a id="get-the-game-files-on-a-mac"></a>

## Get the Game Files on a Mac or Linux

You need the **offline backup installer** from GOG. The **Download and Install Now** button gives you GOG Galaxy's
Windows installer, which can't install the game on a Mac or Linux.

1. Sign in to [GOG](https://www.gog.com/account) and open the game in your library.
2. Under **Download Offline Backup Game Installers**, download **Call of Cthulhu: Dark Corners of the Earth** 1.0(A),
   about 1.2 GB. You get a file named `setup_call_of_cthulhu_...exe`.
3. Open the launcher and drop the file on its window, or click **Choose Installer**. The launcher takes the
   game out of the installer without running it and puts it in the **DCoTE** folder in your **Games** folder.

If you have the GOG release installed on a Windows PC, you can copy its game folder to your computer and drop that on the
window instead. The Steam release doesn't work, because its exe is encrypted.

## Bring Saved Games from Windows

This hasn't been tested yet. Keep a copy of your saves.

1. On the PC, open **Documents > Bethesda > Call of Cthulhu**.
2. On the Mac or Linux computer, open the launcher's **Game** page and click **Show in Finder** or **Open** next to
   **Saved games**.
3. Copy the saved games from the PC folder to the same place in that folder.

## Install on Linux

Download `DCoTE_Launcher_<version>_Linux.tar.xz` from
[Releases](https://github.com/coreydwillis/DCotE-Launcher/releases/latest), or build it yourself with `platforms/linux/build.sh`.

On SteamOS, Bazzite, and other systems that use Flatpak, follow [Install on SteamOS or Bazzite](#install-on-steamos-or-bazzite) instead.

Install the packages for your distribution:

| Distribution | Command |
|---|---|
| Debian, Ubuntu | `sudo apt install python3-gi gir1.2-gtk-4.0 gir1.2-adw-1` |
| Fedora | `sudo dnf install python3-gobject gtk4 libadwaita` |
| Arch | `sudo pacman -S python-gobject gtk4 libadwaita` |

Then unpack the file and install the launcher for your user:

```sh
tar -xf DCoTE_Launcher_*_Linux*.tar.xz
DCoTE_Launcher/install.sh
```

Start it from your app menu or with `dcote-launcher`. To remove it, run `DCoTE_Launcher/install.sh --uninstall`. Your saves
and settings stay in `~/.local/share/dcote-recomp`.

### Update on Linux

When a new version is out, the launcher asks whether to install it (at most once a day, or with **Check now** in
Settings). **Install and restart** downloads the `.tar.xz` from the release, checks it against the SHA-256 that GitHub
lists for it, installs it with its own `install.sh` in the same place, and starts the new launcher. If the new version
doesn't start, the launcher puts the old one back and says so.

This works for a launcher that `install.sh` installed in a folder you can change, such as `~/.local`. When you run it
from where you unpacked it, or installed it as root in `/usr/local`, the launcher opens the release page instead, and you
update by hand as you installed it. Test builds of one system (tags such as `v0.6.9-linux.18`) aren't offered as updates.
The Flatpak for SteamOS and Bazzite opens the release page too; see [Update or Remove](#update-or-remove).

## Install on SteamOS or Bazzite

The `SteamOS_Bazzite.flatpak` file has everything the launcher needs. It's made for the Steam Deck and other devices with
SteamOS, for the KDE and GNOME editions of Bazzite, and for other systems with Flatpak. The launcher and the game have been
tested on Bazzite. On a Steam Deck, nobody has tried them yet.

1. On SteamOS, hold the power button and select **Switch to Desktop**.
2. Download `DCoTE_Launcher_<version>_SteamOS_Bazzite.flatpak` from
   [Releases](https://github.com/coreydwillis/DCotE-Launcher/releases/latest).
3. Double-click the file to install it with Discover on SteamOS, or Bazaar on Bazzite. If it doesn't open, enter this in a
   terminal:

   ```sh
   flatpak install --user ~/Downloads/DCoTE_Launcher_*_SteamOS_Bazzite*.flatpak
   ```

4. Open **Dark Corners of the Earth Launcher** from your app menu.
5. Choose the game. If you don't have it on this computer, use
   [GOG's offline backup installer](#get-the-game-files-on-a-mac-or-linux).
6. Click **Play** once on the desktop. The first start takes longer, because it prepares the game.

### Play in Gaming Mode

1. On the desktop, right-click the launcher in your app menu and select **Add to Steam**. You can also use
   **Games > Add a Non-Steam Game to My Library** in Steam.
2. In Steam, open the launcher's **Properties**.
3. Add ` --play` to the end of **Launch Options**.

Steam now starts the game right away, without the launcher's window. To change settings, open the launcher on the desktop.

### Update or Remove

Bazaar says that the launcher is already installed when you open a newer file. Update it in a terminal instead:

```sh
flatpak install --user ~/Downloads/DCoTE_Launcher_<version>_SteamOS_Bazzite.flatpak
```

You can also uninstall the launcher and then open the newer file. Keep its data if the app store asks.

To remove the launcher, uninstall it in Discover or Bazaar, or enter this:

```sh
flatpak uninstall --user io.github.coreydwillis.DCoTELauncher
```

Your saves and settings stay in `~/.var/app/io.github.coreydwillis.DCoTELauncher/data/dcote-recomp`. To keep the saves of
the other Linux download, copy the contents of `~/.local/share/dcote-recomp` there.

### Flatpak Permissions

The launcher can open only these folders:

| Folder | Why |
|---|---|
| `~/Games` | The game that comes out of GOG's installer, and games from Heroic and Lutris |
| `~/Downloads`, to read | GOG's offline backup installer |
| Heroic's list of games, to read | To find the game |
| The folders of Bottles, and `~/.wine/drive_c` | To find the game in them, and add mod packs to it |

If the game is somewhere else, such as on another drive, click **Choose Folder** and select the game's folder. The system then
lets the launcher open that folder. If you used version 0.5.3 or earlier, you may have to do this once after the update.

App stores say that the launcher has proprietary code, or that its source isn't public. They show this for every license that
isn't a free software license, and the launcher's license doesn't allow commercial use. The source is
[on GitHub](https://github.com/coreydwillis/DCotE-Launcher).

Controllers need Flatpak 1.16 or later. App stores also list the microphone, because Flatpak has one permission for
playing and recording sound. The launcher and the game only play sound.

## Folders

| Folder | Contents |
|---|---|
| `dcotemod.commit` | The commit of DCoTE Mod Studio that `dcotemod` is built from, also for Windows |
| `shared/` | Texts, settings, game data and product details, used by both launchers |
| `macos/` | Swift package: `LauncherCore` (game search, version check, settings, mod packs), the app, its icon and its tests |
| `linux/` | Python package: `core` (no GTK) and `ui`, plus tests, the install script, `build.sh`, which builds the download, and `flatpak.sh`, which makes a Flatpak of it |
| `tools/` | `make_demo_game.py`, a stand-in game folder with no game files, for tests and screenshots. `sync_strings.py`, which copies the texts of the Windows launcher to `shared/`. `check_settings.py`, which checks that the launchers have the same settings |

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
