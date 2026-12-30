# Roadmap

> What works today, and what's planned for the launcher.

Links go to the issue that tracks each item. Plans can change, and there are no set dates.

## Available Today

- The GOG release 1.0(A) on Windows 10 and 11
- Full monitor resolution, with centered 4:3 menus and HUD on wide screens
- Fullscreen, borderless, and windowed modes that survive Alt+Tab, with a 60 fps cap
- Field of view from 50% to 160%
- Anti-aliasing, anisotropic filtering, shader packs, and optional film grain
- Fixture glow for supported lights ([#66](https://github.com/coreydwillis/DCotE-Launcher/issues/66))
- Working in-game brightness and screen flashes
- Mouse look that is the same at any frame rate, and key bindings in the launcher
- Xbox, DualShock 4, and DualSense controllers, with analog walking and lean
- Subtitle color, size, and background, and weaker shakes and flashes
- Stereo headphone and 5.1 audio profiles
- Bodies After Death, loading screen time, intro video choices, and cheats
- Mod packs from DCoTE Mod Studio, including packs that rebuild level scripts
- Crash reports
- ReShade, from your own download
- Launchers for macOS and Linux that run the game without Wine, tested with the game on macOS 26 and Bazzite

## In Progress

| Item | Issue |
|---|---|
| Comparing Xbox and PC lighting on characters and props | [#65](https://github.com/coreydwillis/DCotE-Launcher/issues/65) |
| In-game checks of blue and red lamp glow | [#97](https://github.com/coreydwillis/DCotE-Launcher/issues/97) |
| A crash when skipping some in-game cutscenes | [#63](https://github.com/coreydwillis/DCotE-Launcher/issues/63) |
| Tests and missing features on macOS and Linux | [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57) |

## Planned

| Item | Issue |
|---|---|
| **Controllers** - Button prompts that match your controller, other layouts, and remapping for each button | [#55](https://github.com/coreydwillis/DCotE-Launcher/issues/55) |
| **Graphics** - In-game brightness and shader preview, an FPS overlay, and an optional Xbox menu background | [#55](https://github.com/coreydwillis/DCotE-Launcher/issues/55) |
| **Mods** - Pack updates and conflicts on the **Mods** page, and one source for the code shared with DCoTE Mod Studio | [#56](https://github.com/coreydwillis/DCotE-Launcher/issues/56) |
| **Other releases** - Verify Steam in-game and investigate retail copies | [#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54) |
| **Frame rates above 60 fps** - Caps are available up to 240 FPS. The Gilman Hotel escape passed in-game. Other collision and script cases remain open. | [#53](https://github.com/coreydwillis/DCotE-Launcher/issues/53) |
| **Multiplayer** - [Design](multiplayer.md) for cross-platform 2–16 player deathmatch, two-player co-op and more modes. Start in 01 House with a map-specific roster, pistol starts, weapons and healing pickups, then expand the stock map pool and add votes between rounds. | [#162](https://github.com/coreydwillis/DCotE-Launcher/issues/162) · [Round flow](https://github.com/coreydwillis/DCotE-Recomp/issues/22) |

## Accessibility

The [Accessibility](launcher.md#accessibility) page has subtitle color, size, and background, and the
strength of screen shake, white flashes, view distortion, and control drift.
See [#51](https://github.com/coreydwillis/DCotE-Launcher/issues/51).

Ideas for later:

- Health effects when you're hurt or bleeding
- Other insanity effects, such as hallucinations
- Muzzle flashes and flickering lights
- Another way to show an effect you turn off, such as a colored edge or an icon

## macOS and Linux

The game runs natively on macOS 26 with the macOS launcher. It has the fixes, options, and mod packs of the Windows version. The version for Linux uses the same code, and the game has been played with it on Bazzite. It hasn't been tested on a Steam Deck or with the download for other distributions.

| Step | Status |
|---|---|
| **Play on Linux** - Start the game without Wine from a native launcher, with the settings and mod packs of the Windows version. See [macOS and Linux Launchers](../platforms/README.md) | Available. What's left is in [#129](https://github.com/coreydwillis/DCotE-Launcher/issues/129) |
| **Graphics on Linux** - The effects of the macOS version | Planned, [#131](https://github.com/coreydwillis/DCotE-Launcher/issues/131) |
| **Play on macOS** - Include [DCoTE Recomp](https://github.com/coreydwillis/DCotE-Recomp), a fork of [Alyx-ML's native macOS version](https://github.com/Alyx-ML/Call-of-Cthulhu-Dark-Corners-of-the-Earth-MacOS-Metal), in the macOS launcher | Available |
| **Fixes on macOS** - Bring the Windows fixes to the macOS version | Available. What's left is in [#128](https://github.com/coreydwillis/DCotE-Launcher/issues/128) |
| **Proton and Wine** - Test the game, the fixes, and the launcher, and document what works ([#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54)) | Planned |

If you have experience with decompilation or recompilation projects, or with running Windows games on macOS and Linux,
your help is welcome on [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57).

## Related

- [Launcher issue tracker](https://github.com/coreydwillis/DCotE-Launcher/issues)
- [DCoTE Mod Studio roadmap](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/roadmap.md)
- [Development](development.md)
