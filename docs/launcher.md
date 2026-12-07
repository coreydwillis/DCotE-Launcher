# Using the launcher

> Every page of the launcher, what each setting does, and how to use it with a controller.

The launcher opens on **Graphics**. Pick a page on the left, change what you need, and select **Play**. **Apply**
saves without starting the game, and **Close** leaves without saving.

The launcher follows your Windows settings: light or dark mode, the accent color, high contrast, and the Windows 11
or Windows 10 style. It changes with them while it is open.

The line at the bottom left is something a character says in the game. The launcher reads the spoken lines from your
copy of the game with `dcotemod` and keeps a hundred of them in `%LOCALAPPDATA%\DCoTE Launcher\quotes.txt`. Delete
that file to pick new ones. No game text comes with the launcher.

| Light | Dark |
|---|---|
| ![Graphics, light](images/launcher-graphics-light.png) | ![Graphics, dark](images/launcher-graphics-dark.png) |

## Graphics

| Setting | What it does |
|---|---|
| **Resolution** | **Automatic** reads your monitor on every start. The game's interface can't go wider than about 3276 pixels, so wider monitors render at 3264 pixels wide with the monitor's aspect ratio (4K: 3264 x 1836) and are scaled up |
| **Custom resolution** | Select the check box to enter a size that isn't in the list. The list is turned off while it's on. A width and height, such as `2560x1440` (1440p), sets both. A width alone, such as `2560`, gives 16:9 |
| **Display mode** | **Fullscreen (60 Hz)**, **Borderless window** or **Window**. All three survive Alt+Tab |
| **Anti-aliasing** | MSAA, as offered by your graphics card |
| **Texture filtering** | Trilinear, or up to 16x anisotropic |
| **VSync** | Waits for the monitor's refresh. With it off, a frame limiter keeps the game at 60 fps |
| **Full-screen menu images** | Stretches full-screen pictures, such as menus and loading screens, to fill a wide screen. Off shows them at their own aspect ratio |
| **Film grain and scratches** | The game's noise and film scratches, strongest in cutscenes. On by default, as in the original |

The frame rate is always capped at 60 fps. Above that, the game's scripts hang and the known stairs and bookcase bugs
appear.

## Sound

![Sound](images/launcher-sound-light.png)

The game mixes all of its sound in software with FMOD Ex and follows the speaker setup in Windows. There is no EAX or
hardware 3D sound in the PC version, so the launcher adds none.

| Setting | What it does |
|---|---|
| **Speakers** | Shows the Windows speaker setup. **Windows sound** opens the Windows settings to change it |
| **Subtitles** | Turns subtitles on or off |

Set the volume levels in the game's own menu.

## Mouse & Keyboard

![Mouse & Keyboard](images/launcher-mouse-keyboard-light.png)

The original turns about 0.35 degrees per mouse count, which was made for 400 DPI mice and is far too fast on a
modern one. It also turns further when the frame rate drops.

| Setting | What it does |
|---|---|
| **Modern mouse control** | The same turn at any frame rate, with no smoothing or acceleration |
| **Sensitivity** | On the Counter-Strike scale (0.022 degrees x value per count). If you know your value from other shooters, use the same one |
| **Invert mouse** | Up looks down |
| **Key bindings** | Double-click a binding, or select **Change**, then press a key, mouse button or wheel. Esc cancels. Hold Del to clear |

**Original** and **Modern (WASD)** load a complete key layout. The bindings are saved in the game's own options, so
the game's menu shows the same layout. They appear after the game has been started once.

## Controller

![Controller](images/launcher-controller-light.png)

| Setting | What it does |
|---|---|
| **Use controller** | Turns controller support on or off. The status line shows whether a pad is connected |
| **Camera speed** | How fast the right stick turns the view |
| **Invert camera vertically** | Up looks down |
| **Layout** | The button layout, with the keys each button presses. It follows your key bindings |

See [Controllers](controller.md) for the full layout.

## Game

![Game](images/launcher-game-light.png)

| Setting | What it does |
|---|---|
| **Game language** | The language the game starts in |
| **Intro videos** | Which intro videos play at startup. **Skip recommended** skips the copyright notice and the Bethesda logo, and keeps the Headfirst logo, the warning and the Call of Cthulhu intro. **Skip all** skips all five. **Custom** lets you pick each video. Story videos always play |
| **Large Address Aware** | Lets the 32-bit game use 4 GB of memory instead of 2 GB, which helps with large textures and mods. Changes one bit in the game's exe. The original is backed up |
| **24-hour time in save names** | With a 12-hour (AM/PM) Windows time format, the game can't overwrite full save slots. This fixes it for the game only |
| **Saved games** | **Open** shows the folder with your saves |

## Mods

![Mods](images/launcher-mods-light.png)

Lists your mod packs and applies the ticked ones when you select **Play**. See [Mods](mods.md).

## About

![About](images/launcher-about-light.png)

Shows the launcher's version, your game folder and version, and the language of the launcher. From here you can
open this guide (**Readme**), the game's manual, DCoTE Mod Studio's page, the game folder, or **Uninstall**. The
**Credits** section links to the original HD Patch, DCoTE Mod Studio, the Widescreen Fixes Pack and the license.

The launcher is in English or German. **Automatic** follows the Windows language.

**Check for updates on start** asks GitHub for a newer launcher at most once a day and offers to open the release
page. **Check now** asks right away. Nothing is downloaded or installed. Turn the switch off to stop the check.

## Use the launcher with a controller

| Button | Action |
|---|---|
| D-pad or left stick | Move between settings, and change the selected one |
| A / Cross | Turn a switch on or off, or open a list |
| LB and RB / L1 and R1 | Previous and next page |
| Y / Triangle | **Apply** |
| Start / Options | **Play** |

The bottom bar shows these hints when a controller is connected.

## Related

- [Getting started](getting-started.md)
- [Controllers](controller.md)
- [Troubleshooting](troubleshooting.md)
