# Roadmap

> What works today, and what's planned for the launcher.

Links go to the issue that tracks each item. Plans can change, and there are no set dates.

## Available Today

- The GOG release 1.0(A) on Windows 10 and 11
- Full monitor resolution, with centered 4:3 menus and HUD on wide screens
- Fullscreen, borderless, and windowed modes that survive Alt+Tab, with a 60 fps cap
- Field of view from 50% to 160%
- Anti-aliasing, anisotropic filtering, shader packs, and optional film grain
- Working in-game brightness and screen flashes
- Mouse look that is the same at any frame rate, and key bindings in the launcher
- Xbox, DualShock 4, and DualSense controllers, with analog walking and lean
- Subtitle color, size, and background, and weaker shakes and flashes
- Stereo headphone and 5.1 audio profiles
- Bodies After Death, intro video choices, and cheats
- Mod packs from DCoTE Mod Studio, including packs that rebuild level scripts
- Crash reports

## In Progress

| Item | Issue |
|---|---|
| Xbox lighting that looks the same as PC lighting | [#65](https://github.com/coreydwillis/DCotE-Launcher/issues/65) |
| Lamps and other light sources without a visible glow | [#66](https://github.com/coreydwillis/DCotE-Launcher/issues/66) |
| A crash when skipping some in-game cutscenes | [#63](https://github.com/coreydwillis/DCotE-Launcher/issues/63) |
| Loading screens that pass too quickly to read | [#61](https://github.com/coreydwillis/DCotE-Launcher/issues/61) |
| Previews of the launcher for macOS and Linux | [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57) |

## Planned

| Item | Issue |
|---|---|
| **Controllers** - Button prompts that match your controller, other layouts, and remapping for each button | [#55](https://github.com/coreydwillis/DCotE-Launcher/issues/55) |
| **Graphics** - In-game brightness and shader preview, an FPS overlay, and an optional Xbox menu background | [#55](https://github.com/coreydwillis/DCotE-Launcher/issues/55) |
| **Mods** - Pack updates and conflicts on the **Mods** page, and code shared with DCoTE Mod Studio instead of copied by hand | [#56](https://github.com/coreydwillis/DCotE-Launcher/issues/56) |
| **Other releases** - Steam and retail copies, once each is checked with a real install | [#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54) |
| **Frame rates above 60 fps** - Find where physics, scripts, and timers depend on the frame rate. The cap stays until that's solved | [#53](https://github.com/coreydwillis/DCotE-Launcher/issues/53) |
| **Languages** - Translations for the macOS and Linux previews | |

## Accessibility

The [Accessibility](launcher.md#accessibility) page is a work in progress. It has subtitle color, size, and background, and the
strength of screen shake, white flashes, view distortion, and control drift.
See [#51](https://github.com/coreydwillis/DCotE-Launcher/issues/51).

Still to come:

- Health effects when you're hurt or bleeding
- Other insanity effects, such as hallucinations
- Muzzle flashes and flickering lights
- Another way to show an effect you turn off, such as a colored edge or an icon

## macOS and Linux

The game, the fixes, and the launcher are Windows programs today. Supporting macOS and Linux is a long-term goal.

| Step | Status |
|---|---|
| **Native launchers** - Find the game, check its version, and show its mod packs. See [macOS and Linux Launchers](../platforms/README.md) | Preview |
| **Proton and Wine** - Test the game, the fixes, and the launcher, and document what works ([#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54)) | Planned |
| **Settings and playing** - Change settings, install the fixes, and start the game from the native launchers | Being researched |
| **Native graphics and input** - Learn from decompilation and recompilation projects what a native build of the fixes would need | Being researched |
| **Mods everywhere** - Apply mod packs on every system with `dcotemod` | Being researched |

If you have experience with decompilation or recompilation projects, or with running Windows games on macOS and Linux,
your help is welcome on [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57).

## Related

- [Launcher issue tracker](https://github.com/coreydwillis/DCotE-Launcher/issues)
- [DCoTE Mod Studio roadmap](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/roadmap.md)
- [Development](development.md)
