# Using the Launcher

> Every page of the launcher, what each setting does, and how to use it with a controller.

The launcher opens on **Display**. Pick a page on the left, change what you need, and select **Play**. **Apply** saves
without starting the game. **Close** leaves without saving. Changes take effect the next time the game starts.

The launcher follows your Windows settings: light or dark mode, the accent color, high contrast, and the Windows 11 or
Windows 10 style.

## Show Only the Core Settings

The **KISS** switch at the top right hides everything you don't need to get the game running. Hover over it to see **Keep It Simple Stupid**. It's
off by default, and the launcher remembers your choice.

| Page | What stays |
|---|---|
| **Display** | Resolution, display mode, and field of view. A custom resolution stays if you use one |
| **Compatibility** | Large Address Aware and the single-core option |
| **Sound** | Speaker output |
| **Mouse & Keyboard** | Everything except the cursor size |
| **Controller** | Everything except analog lean |
| **Game** | Language, intro videos, **Bodies After Death**, and **Loading Screens** |
| **Accessibility** | Everything |
| **Settings** | Everything except crash reports |
| **About** | Everything |

**Graphics**, **ReShade**, **Cheats**, and **Mods** are hidden. Hidden settings keep their values and still apply, so
cheats and mods you turned on stay on.

## Display

![Display](images/launcher-display-light.png)

| Setting | What it does |
|---|---|
| **Resolution** | **Automatic** uses your monitor's native resolution. In a window, it uses the largest size that fits the screen. You can also choose another resolution it supports. On wide screens, menus and the HUD stay in a centered 4:3 area while the 3D view fills the screen |
| **Custom resolution** | Select the check box to enter a size that isn't in the list, such as `2560x1440` (1440p). A width alone, such as `2560`, gives 16:9 |
| **Display mode** | **Fullscreen (60 Hz)**, **Borderless window**, or **Window**, which you can drag by its title bar. All three survive Alt+Tab |
| **Vertical field of view** | Widens or narrows the gameplay camera, from 50% to 160%. 100% is the original view |
| **VSync** | Syncs frames to the display. With it off, a frame limiter keeps the game at 60 fps |

The game is always capped at 60 fps. Above that, scripts break and the known stairs and bookcase bugs appear.

## Graphics

![Graphics](images/launcher-graphics-light.png)

### Image Quality

| Setting | What it does |
|---|---|
| **Anti-aliasing** | Smooths edges with up to 8x MSAA. Higher levels cost more GPU time |
| **Texture filtering** | Trilinear, or up to 16x anisotropic |

### Lighting and Effects

| Setting | What it does |
|---|---|
| **Lighting** | **PC** uses the game's own shaders. **Xbox** uses lighting adapted from [CoCFix](https://github.com/cerwym/CoCFix). It shows on characters and props. Scenery looks almost the same |
| **Character lighting** | Matches the **Lighting** setting by default. Choose **PC** or **Xbox** to light characters separately from the scenery |
| **Character highlights** | Sets how strongly characters shine with Xbox character lighting |
| **Lamp glow** | Shows the glow around lamps, which the PC version leaves out. Small lamps glow less than large ones. On by default |
| **Brightness curve** | **Xbox** gives a darker picture at the same in-game brightness |
| **Shader pack** | Turns on one shader-only mod pack and turns off the others. To combine several, use the **Mods** page |
| **Film grain and scratches** | The game's noise and film scratches, strongest in cutscenes. On by default |
| **Keep videos in 4:3** | Adds side bars on wide screens, so intro videos and prerecorded cutscenes keep their shape. On by default |

A shader supplied by a mod takes priority over the **Lighting** setting.

### Textures

[Sharp Corners of the Earth](https://www.nexusmods.com/callofcthulhudarkcornersoftheearth/mods/1) by Ridiculous Death
replaces the game's textures with versions at four times the resolution. The launcher doesn't include it. You download
it, and the launcher puts the files in place.

1. Select **Open page** and download the main file and **Patch 1** from Nexus Mods.
2. Select **Choose archives** and pick both files, in any order. If you already unpacked them, use **Choose folder**.
3. Select **Apply** or **Play**.

The switch turns the pack on or off. The game's own files are never replaced. **Remove** deletes the pack from the game
folder and keeps your downloads.

- **Space** - The pack takes about 5.5 GB in the game folder.
- **Memory** - Keep **Compatibility > Large Address Aware** on.
- **Mods** - If a mod pack changes the same file, the mod's version is used.
- **Sharpness** - The game blurs textures. The pack's author recommends sharpening them with qUINT. See [ReShade](#reshade).

If you copied the pack into the game folder yourself, it already works and the launcher can't turn it off.

## ReShade

![ReShade](images/launcher-reshade-light.png)

[ReShade](https://reshade.me) adds effects such as sharpening and color correction to the finished picture. The launcher
doesn't include it or any effects. You download what you want, and the launcher sets it up.

### Set Up ReShade

1. On the **ReShade** page, select **Open page** next to each download you want, and save the file:

   | Download | What it adds |
   |---|---|
   | [ReShade](https://reshade.me/#download) by crosire | The current version of ReShade. You don't need to run its setup file |
   | [Nostalgy ReShade](https://www.nexusmods.com/callofcthulhudarkcornersoftheearth/mods/12) by Losk333 | A finished look for this game, with ReShade 5.3 and effects |
   | [qUINT](https://github.com/martymcmodding/qUINT) by Pascal Gilcher | Sharpening and more. Select **Code**, then **Download ZIP** |
   | [Standard effects](https://github.com/crosire/reshade-shaders/tree/slim) | The base files that effects need. Only for a setup without Nostalgy |

2. Select **Choose file** next to the same item and pick the file you downloaded. A check mark and **(added)** show
   that it's in place.
3. Set the effects the way you like, then select **Apply** or **Play**.

If you unpacked a download yourself, use **Choose folder** under **Other files**. Other packs of ReShade effects go there
too.

For sharper textures without a new look, use ReShade, qUINT, and the standard effects.

### Settings

| Setting | What it does |
|---|---|
| **Use ReShade** | Turns ReShade on or off without removing it |
| **Preset** | The ReShade preset to use and change |
| **Sharpening** | Brings back detail that the game blurs. Needs qUINT |
| **Smooth edges (SMAA)** | Anti-aliasing on the finished picture |
| **Bloom** | A glow around bright areas. Needs qUINT or Nostalgy |
| **Film colors** | A Technicolor look |
| **CRT screen** | Scanlines and curvature |
| **Color** | Exposure, contrast, and saturation. One switch for all three. Needs qUINT or Nostalgy |

An effect you haven't added is grayed out. The launcher changes only what you change here, so settings you make in
ReShade's own menu are kept.

In the game, Home opens ReShade's menu with all settings, and Insert turns the effects on or off. If the mouse doesn't
work in the menu, use Ctrl+Tab, the arrow keys, and Space. Effects that use depth need **Anti-aliasing** off.

**Remove** deletes everything that was added here, including your changes to it. Only add files from sources you trust,
because ReShade runs inside the game.

## Compatibility

![Compatibility](images/launcher-compatibility-light.png)

| Setting | What it does |
|---|---|
| **Large Address Aware** | Lets the 32-bit game use 4 GB of memory instead of 2 GB, for large textures and mods. New installs turn it on |
| **Single CPU core** | Try this for repeated crashes. It can reduce performance. Off by default |

## Sound

![Sound](images/launcher-sound-light.png)

| Setting | What it does |
|---|---|
| **Speakers** | Shows your Windows speaker setup. **Windows sound** opens the Windows settings to change it |
| **Audio profile** | **Speakers (default)** keeps the game's own mix. **Headphones (stereo)** requests stereo. **5.1 surround** requests six channels |

Use **5.1 surround** only with physical surround speakers. On stereo speakers or headphones, loud effects may distort
and dialogue may drop out, even if Windows reports surround support.

Set the volume levels in the game's own menu. Subtitles are on the [Accessibility](#accessibility) page.

## Mouse & Keyboard

![Mouse & Keyboard](images/launcher-mouse-keyboard-light.png)

| Setting | What it does |
|---|---|
| **Modern mouse control** | Turns the view by the same amount at any frame rate, with no smoothing or acceleration. The in-game slider is ignored |
| **Sensitivity** | Uses the Counter-Strike scale. If you know your value from other shooters, enter the same one |
| **Invert mouse** | Reverses vertical look |
| **Menu cursor size** | **Automatic** scales the cursor above 720p. **100%** is the original size |
| **Key bindings** | Double-click a binding, or select **Change**, then press a key, mouse button, or wheel. Esc cancels. Hold Del to clear it |

**Modern (WASD)** and **Original** load a complete key layout. **Modern (WASD)** is the default for new players and for
**Reset all settings**. Updating doesn't change key bindings you already have.

| Action | Modern (WASD) | Original |
|---|---|---|
| Backwards | S | X |
| Action | F | S |
| Look strafe | V | F |
| Inventory | Tab | I |
| Hide or show weapon | X | Z |

All other keys are the same. Letters are for a US keyboard. Resetting the options in the game also loads the modern keys.

Bindings are saved in the game's own options, so they appear in the launcher after you start the game once.

## Controller

![Controller](images/launcher-controller-light.png)

| Setting | What it does |
|---|---|
| **Use controller** | Turns controller support on or off, and shows whether a controller is connected |
| **Camera speed** | How fast the right stick turns the view |
| **Invert camera vertically** | Reverses vertical look |
| **Vibration** | Plays the game's rumble on Xbox (XInput) controllers. On by default |
| **Analog lean** | Click the left stick to switch leaning on or off, then tilt it to lean. Off by default |
| **Layout** | Shows what each button does |

See [Controllers](controller.md) for the full layout.

## Game

![Game](images/launcher-game-light.png)

| Setting | What it does |
|---|---|
| **Game voices** | Original voices, or Czech dubbing after importing the fan dub |
| **Game language** | English, German, or French |
| **Intro videos** | Which intro videos play at startup. **Skip recommended** skips the copyright notice and the Bethesda logo. **Custom** lets you pick each video. Story videos always play |
| **Allow skipping the legal notice** | Lets you dismiss the copyright notice with a button press when it plays. On by default |
| **Bodies After Death** | How long bodies stay. See [Bodies After Death](#bodies-after-death) |
| **Loading Screens** | How long hints stay up while a level loads. See [Loading Screens](#loading-screens) |
| **24-hour time in save names** | With a 12-hour (AM/PM) Windows time format, the game can't overwrite full save slots. This fixes it, for the game only |
| **Saved games** | **Open** shows the folder with your saves |

### Loading Screens

On a fast drive, a level is ready before its first hint appears. This setting keeps the screen up.

| Option | What it does |
|---|---|
| **Game Original** | Closes the screen when the level is ready. This is the default |
| **At Least 5 Seconds**, **At Least 10 Seconds**, **At Least 20 Seconds** | Keeps the screen up for that time, counted from when it appeared |
| **Until I Press a Button** | Keeps the screen up until you continue |

To continue, press **Space**, **Enter**, **Esc**, the left mouse button, **A**, or **Start**. To see the next hint, press the
right arrow or D-pad right.

### Bodies After Death

Sets how long bodies stay after combat and scripted deaths before they fade.

| Option | What it does |
|---|---|
| **Game Original** | Keeps the game's own timing |
| **Stay 1 Minute**, **Stay 5 Minutes**, **Stay 15 Minutes** | Bodies fade after that time. **Stay 5 Minutes** is the default |
| **Never Fade** | Bodies stay until the level unloads |

The story can still hide or remove a character. A mod pack or Mod Studio project can set its own time, which replaces
this setting. In Mod Studio, select **Use Launcher Setting** to keep the launcher's choice. See the
[Mod Studio guide](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/studio/logic.md#bodies-after-death).

### Czech Dubbing

The launcher can play the Czech fan dub by Vodníčkové:

1. On the **Game** page, select **Get Czech dub** and download it.
2. Select **Choose ZIP** or **Choose folder** and pick your download.
3. Set **Game voices** to **Čeština (dabing)**, then select **Apply** or **Play**.

The original voice files aren't replaced. **Original voices** switches back, and uninstalling the launcher removes the
dub. If a mod changes the same sound, the mod's is
used. Menus and subtitles follow **Game language**. The dub's optional prerecorded videos aren't imported.

## Accessibility

![Accessibility](images/launcher-accessibility-light.png)

Changes apply the next time you start the game.

### Subtitles

The preview on the page shows roughly how a line will look.

| Setting | What it does |
|---|---|
| **Show subtitles** | Turns subtitles on or off |
| **Text color** | White, yellow, green, or light blue. These are solid, while the original is white at 60% opacity |
| **Text size** | 50% to 200% of the original size |
| **Background opacity** | How solid the dark bar behind the text is. The original is 80% |

For another color, set `SubtitleColor` in the `[Accessibility]` section of `Engine\scripts\CoCHD.ini` to six hex digits,
such as `FFB000`.

### Motion and Effects

![Motion and effects](images/launcher-accessibility-effects-light.png)

100% is the original, and 0% turns the effect off.

| Setting | What it does |
|---|---|
| **Screen shake** | Camera shake from explosions, impacts, and scripted scenes. Controller vibration stays the same |
| **White flashes** | Flashes that cover the whole screen. Muzzle flashes and black flashes stay |
| **View distortion** | Blurring, motion blur, and warping at low sanity |
| **Control drift** | Dizziness that turns the direction of your controls |

To turn off vibration, use the [Controller](#controller) page. To hide film grain, use [Graphics](#graphics).

## Cheats

![Cheats](images/launcher-cheats-light.png)

All cheats are off by default. They work with the tested GOG release.

| Group | Options |
|---|---|
| **Gameplay** | God mode, infinite ammo, all weapons, and double escape time in the air-filled tunnels |
| **Unlocks** | Difficulty levels, the cinematics gallery, bonus content, and the extended ending |
| **Cutscenes** | Hides film grain and letterboxing in real-time cutscenes |
| **Developer options** | Debug menu (F1), developer continue, fly mode, reach arm, and a starting map for **New Game** |

- **Difficulty levels and cinematics** - Start a new game once to unlock them. Unlocks can stay in your profile after you
  turn the cheat off.
- **Fly mode** - Turn on **Debug menu** as well, so you can return to normal movement with F1.
- **All weapons** - Carrying a gun the level doesn't normally give you can crash the game during scripted actions. If it
  does, turn the cheat off and load a save from before you received the weapons.
- **Mods** - If a mod replaces a level's scripts, cheats that change those scripts are skipped. **All weapons** still
  works with compatible levels rebuilt by Mod Studio.

## Mods

![Mods](images/launcher-mods-light.png)

Lists your mod packs and applies the ticked ones when you select **Play**. See [Mods](mods.md).

## Settings

![Settings](images/launcher-settings-light.png)

| Setting | What it does |
|---|---|
| **Language** | The launcher's language: English, German, Spanish, French, Japanese, or Czech. **Automatic** follows Windows. The game's own language is on the **Game** page |
| **Check for updates on start** | Asks GitHub for a newer version at most once a day. Nothing is downloaded or installed. **Check now** asks right away |
| **Crash reports** | Writes a text report to `Engine\crashes` when the game crashes. On by default |
| **Crash minidumps** | Saves a small memory dump with the crash report. Off by default |
| **Reset all settings** | Returns every page to its defaults |
| **Uninstall the launcher** | Restores the game's original files. Your saved games stay |

Crash reports and minidumps stay on your PC.

### Reset All Settings

**Reset** loads the defaults of a new install on every page. Nothing is saved until you select **Apply** or **Play**, so
you can check the result first, or select **Close** to keep your settings.

- **Reset** - All launcher settings, key bindings (to **Modern (WASD)**), cheats, and values edited by hand in `CoCHD.ini`.
- **Kept** - Your game language, mods, saved games, and the launcher's own language and update settings.

## About

![About](images/launcher-about-light.png)

Shows the launcher's version, your game folder, and whether the launcher was tested with your game version. From here you can:

- Open the project pages of the launcher and DCoTE Mod Studio, the game folder, or the readme.
- Open your own copy of the game manual. The launcher asks where the PDF is the first time.
- See who the launcher builds on. [Credits](../CREDITS.md) has the full list with links.

## Quotes

The line at the bottom left is something a character says in the game. The launcher reads up to 100 lines from your copy
of the game and keeps them in `%LOCALAPPDATA%\DCoTE Launcher\quotes.txt`. Delete the file to build the list again. No
game text comes with the launcher.

## Use the Launcher With a Controller

| Button | Action |
|---|---|
| D-pad or left stick | Move between settings, and change the selected one |
| A / Cross | Turn a switch on or off, or open a list |
| LB and RB / L1 and R1 | Previous and next page |
| Y / Triangle | **Apply** |
| Start / Options | **Play** |

The bottom bar shows these hints when a controller is connected.

## Related

- [Getting Started](getting-started.md)
- [Controllers](controller.md)
- [Troubleshooting](troubleshooting.md)
