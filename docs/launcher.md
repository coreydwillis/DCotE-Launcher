# Using the launcher

> Every page of the launcher, what each setting does, and how to use it with a controller.

The launcher opens on **Display**. Pick a page on the left, change what you need, and select **Play**. **Apply**
saves without starting the game, and **Close** leaves without saving.

The launcher follows your Windows settings: light or dark mode, the accent color, high contrast, and the Windows 11
or Windows 10 style. It changes with them while it is open.

The line at the bottom left is something a character says in the game. The launcher reads the spoken lines from your
copy of the game with `dcotemod` and keeps a hundred of them in `%LOCALAPPDATA%\DCoTE Launcher\quotes.txt`. Delete
that file to pick new ones. No game text comes with the launcher.

| Light | Dark |
|---|---|
| ![Graphics, light](images/launcher-graphics-light.png) | ![Graphics, dark](images/launcher-graphics-dark.png) |

## Display

| Setting | What it does |
|---|---|
| **Resolution** | **Automatic** reads your monitor's full resolution on every start. On wide displays, menus and HUD elements are centred in a 4:3 area while the 3D view fills the screen |
| **Custom resolution** | Select the check box to enter a size that isn't in the list. The list is turned off while it's on. A width and height, such as `2560x1440` (1440p), sets both. A width alone, such as `2560`, gives 16:9 |
| **Display mode** | **Fullscreen (60 Hz)**, **Borderless window** or **Window**. All three survive Alt+Tab |
| **Vertical field of view** | Drag the slider or focus it and use the arrow keys to set the gameplay camera multiplier from 50% to 160% in 1% steps. Walking, running, and crouching keep their own camera angles and transitions. Set it to 100% for the original framing |
| **VSync** | Syncs frames to the display. With it off, a frame limiter keeps the game at 60 fps |

The game is capped at 60 fps to avoid broken scripts and the known stairs and bookcase bugs.

The GOG player settings include separate `FieldOfVision`, `FieldOfVisionSneakMode`, and
`FieldOfVisionMax` values alongside special camera settings. The launcher multiplies the angle
chosen by the player camera after its movement-state interpolation. Aspect correction still
uses the display dimensions. In-game comparison at 4:3, 16:9, and ultrawide is tracked in
[launcher issue #45](https://github.com/coreydwillis/DCotE-Launcher/issues/45).

## Graphics

### Image quality

| Setting | What it does |
|---|---|
| **Anti-aliasing** | MSAA smooths edges. Higher sample counts cost more GPU time |
| **Texture filtering** | Trilinear, or up to 16x anisotropic |

### Lighting and effects

| Setting | What it does |
|---|---|
| **Lighting** | **PC** uses the stock shaders. **Xbox** uses the CoCFix profile for lightmaps, character lighting and highlights, and movable objects |
| **Character lighting** | Follows the lighting preset by default. Choose **PC** to keep stock characters with Xbox scenery, or choose **Xbox** for the reverse |
| **Character highlights** | Sets specular strength for the Xbox character shaders. A lower setting reduces shine |
| **Brightness curve** | **PC** keeps the original slider curve. **Xbox** gives a darker picture at the same in-game setting |
| **Shader pack** | Picks a shader-only pack from the Mods library. Import packs under **Mods**, or add examples from Mod Studio. Selecting a pack here enables it in Mods and deselects the other shader-only packs |
| **Film grain and scratches** | The game's noise and film scratches, strongest in cutscenes. On by default, as in the original |
| **Keep videos in 4:3** | Uses side bars on wide displays to preserve the shape of intro videos and prerecorded cutscenes. On by default |

Choose **PC** under **Lighting** to compare shader packs against the stock game. Shader files supplied by a mod
take priority for the shaders they replace. Other enabled packs stay in their existing load order. To stack
several shader packs instead, enable them under **Mods**.

## Compatibility

| Setting | What it does |
|---|---|
| **Large Address Aware** | On by default for fresh installs. Lets the 32-bit game use up to 4 GB of memory for large textures and mods |
| **Single CPU core** | An optional workaround for repeated crashes. It can reduce performance and defaults to off |
| **Crash reports** | Writes a local report in `Engine\crashes` with exception, display and memory information. On by default |
| **Crash minidumps** | Adds a small memory dump to the report. Off by default |

## Sound

![Sound](images/launcher-sound-light.png)

The game mixes its audio in software with FMOD Ex. Audio profile changes take effect on the next game launch.

| Setting | What it does |
|---|---|
| **Speakers** | Shows the Windows speaker setup. **Windows sound** opens the Windows settings to change it |
| **Audio profile** | **Speakers (default)** keeps the original mix. **Headphones (stereo)** requests stereo. **5.1 surround** requests six-channel output |
| **Subtitles** | Turns subtitles on or off |

Use **5.1 surround** only with physical surround speakers. On stereo speakers or headphones, loud effects such as
gunshots may distort and dialogue may drop out, even if Windows reports surround support. If you hear these symptoms,
choose **Speakers (default)** or **Headphones (stereo)** as appropriate, then restart the game. If FMOD cannot start
a six-channel mix, the launcher retries in stereo.
Set volume levels in the game's own menu.

## Mouse & Keyboard

![Mouse & Keyboard](images/launcher-mouse-keyboard-light.png)

The original turns about 0.35 degrees per mouse count, which was made for 400 DPI mice and is far too fast on a
modern one. It also turns further when the frame rate drops.

| Setting | What it does |
|---|---|
| **Modern mouse control** | The same turn at any frame rate, with no smoothing or acceleration |
| **Sensitivity** | On the Counter-Strike scale (0.022 degrees x value per count). If you know your value from other shooters, use the same one |
| **Invert mouse** | Up looks down |
| **Menu cursor size** | **Automatic** scales the cursor above 720p. **100%** uses the original size |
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
| **Vibration** | Plays game rumble on XInput controllers. On by default |
| **Analog lean** | Click the left stick to toggle sideways leaning. Stick tilt controls how far you lean. Off by default |
| **Layout** | The button layout, with the keys each button presses. It follows your key bindings |

See [Controllers](controller.md) for the full layout.

## Game

![Game](images/launcher-game-light.png)

| Setting | What it does |
|---|---|
| **Game language** | The language the game starts in |
| **Bodies After Death** | Defaults to **Stay 5 Minutes**. Choose **Game Original**, 1, 5 or 15 minutes, or **Never Fade**. An applied Mod Studio or mod-pack policy can override this setting. |
| **Intro videos** | Which intro videos play at startup. **Skip recommended** skips the copyright notice and the Bethesda logo, and keeps the Headfirst logo, the warning and the Call of Cthulhu intro. **Skip all** skips all five. **Custom** lets you pick each video. Story videos always play |
| **Allow skipping the legal notice** | Lets you dismiss the legal video with a button press when it plays. On by default |
| **24-hour time in save names** | With a 12-hour (AM/PM) Windows time format, the game can't overwrite full save slots. This fixes it for the game only |
| **Saved games** | **Open** shows the folder with your saves |

### Bodies After Death

Choose a policy under **Game > Gameplay > Bodies After Death** and apply it before launching the GOG game.
The default is **Stay 5 Minutes**. You can also choose **Stay 1 Minute**, **Stay 15 Minutes**, **Never Fade**,
or **Game Original**. With a timed setting, the original fade animation runs when the wait ends.
**Never Fade** keeps supported bodies visible until the level unloads. Separate story commands that hide
or remove a character still apply.

The hook handles both the death fade and the separate combat cleanup timer. An applied Mod Studio project
or mod pack with an explicit body policy takes precedence. To use the launcher’s choice in a Studio
project, select **Use Launcher Setting**.

[Mod Studio guide](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/studio/logic.md#bodies-after-death)

## Cheats

All cheats are off by default. Apply your choices, then restart the game. Use **New Game** once to unlock
difficulty levels or the cinematics gallery, then return to the menu. Unlocks can remain in your game profile.

| Group | Options |
|---|---|
| **Gameplay** | God mode, infinite ammo, weapons at the start of each level, and doubled escape timers in the air-filled tunnels |
| **Unlocks** | Difficulty levels, cinematics, bonus content, and the extended ending |
| **Cutscenes** | Hide the overlay in in-engine cutscenes |
| **Developer options** | Debug menu (F1), developer continue, fly mode, reach arm, and the new-game map picker |

Enable the **Debug menu** along with **Start in fly mode** so you can return to normal movement.
**All weapons** also works with rebuilt GOG level bundles when they retain the verified
`GeneralPreLevelSetup` script. The other script cheats use stock GOG level archives.

**All weapons** can crash the game during a scripted character action if you carry a gun the level normally
does not give you. Turn off the cheat and reload from before you received the extra weapons if this happens.

**Hide in-engine cutscene overlays** removes grain and letterboxing from real-time cutscenes. Use **Graphics > Keep videos in 4:3** for prerecorded videos and **Game > Intro videos** to choose which startup videos play.

## Mods

![Mods](images/launcher-mods-light.png)

Lists your mod packs and applies the ticked ones when you select **Play**. See [Mods](mods.md).

## About

![About](images/launcher-about-light.png)

Shows the launcher's version, your game folder and version, and the language of the launcher. From here you can
open this guide (**Readme**), the game's manual, DCoTE Mod Studio's page, the game folder, or **Uninstall**. The
**Credits** section links to the original HD Patch, DCoTE Mod Studio, CoCFix and the license.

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

## Known issues

- Skipping an in-game cutscene can crash during a character lookup. The 0.4.10 preview guards one failing lookup and still needs the reported scene retested. [Cutscene crash #63](https://github.com/coreydwillis/DCotE-Launcher/issues/63)
- Loading screens can pass too quickly to read. The display duration is still under investigation. [Loading screens #61](https://github.com/coreydwillis/DCotE-Launcher/issues/61)

## Related

- [Getting started](getting-started.md)
- [Controllers](controller.md)
- [Troubleshooting](troubleshooting.md)
