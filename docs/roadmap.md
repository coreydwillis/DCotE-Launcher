# Roadmap

> What works today, and where the launcher is going next.

| Status | Meaning |
|---|---|
| ✅ | Works and has been tested |
| 🧪 | Built, but not fully checked yet |
| 🔭 | Planned or being researched |

## Today

| Status | Feature |
|---|---|
| ✅ | GOG release 1.0(A) on Windows 10 and 11 |
| ✅ | Full monitor resolution with CoCHD camera correction and centred 4:3 UI remapping |
| ✅ | Alt+Tab-safe fullscreen, borderless and windowed modes, and the 60 fps lock |
| ✅ | Working in-game brightness and flashes, switchable film grain, MSAA and anisotropic filtering |
| ✅ | Frame-rate-independent mouse look and key bindings in the launcher |
| ✅ | Xbox, DualShock 4 and DualSense controllers, with analog walking |
| ✅ | Mod packs from DCoTE Mod Studio, including packs that rebuild level scripts |
| ✅ | A Windows 11 and Windows 10 style launcher that follows light and dark mode and the accent color |
| 🧪 | The **Developer Debug Menu** pack: what the menu offers, and how to open it |
| 🧪 | Audio profiles shipped in 0.4.5. Verify stereo playback and physical 5.1 with gunshots and dialogue. [#58](https://github.com/coreydwillis/DCotE-Launcher/issues/58) |

## Next

### Remaining CoCFix work

| Feature | Where it belongs |
|---|---|
| Device-aware prompts, alternate layouts and per-button remapping | Shared game hook and the launcher's Controller page. Studio picks up the same game hook [#55](https://github.com/coreydwillis/DCotE-Launcher/issues/55) |
| In-game brightness and shader preview, FPS overlay and frame pacing display | Shared game hook. Reuse Studio's shader authoring and the existing shader pack format [#55](https://github.com/coreydwillis/DCotE-Launcher/issues/55) |
| Steam installation and engine compatibility | Game detection and hook checks in both repositories. Verify against a real Steam install before claiming support [#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54) |
| Cheats, unlocks and campaign variants | Studio's pack authoring tools and the launcher Mods page. The All Weapons compatibility check is tracked in [Mod Studio #36](https://github.com/coreydwillis/DCoTE-mods/issues/36). |
| Xbox menu background | Optional replacement from a user-supplied or appropriately licensed image [#55](https://github.com/coreydwillis/DCotE-Launcher/issues/55) |

CoCFix's Blue Light and skybox shaders and the rain vertex values are already present in the GOG build.
Keep the relevant checks in the separate Steam compatibility work.

| Status | Feature |
|---|---|
| 🔭 | Frame rates above 60 fps: find where physics, scripted events, and timers depend on frame rate. Keep the 60 fps cap until those behaviors are verified at higher rates [#53](https://github.com/coreydwillis/DCotE-Launcher/issues/53) |
| ✅ | Gameplay FOV uses the 50–160% scale and survives widescreen projection rebuilds. Released in 0.4.4. [#45](https://github.com/coreydwillis/DCotE-Launcher/issues/45) |
| 🔭 | Other releases of the game, such as Steam and retail copies, where their exe matches the patterns the fixes need [#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54) |
| 🔭 | More launcher languages |
| 🔭 | Mod pack updates and conflicts shown on the **Mods** page, shared with DCoTE Mod Studio's pack format [#56](https://github.com/coreydwillis/DCotE-Launcher/issues/56) |
| 🔭 | Shared code kept in step with DCoTE Mod Studio: `ModPacks.cs` and `MiniJson.cs` are copied by hand, `dcotemod` is bundled from a local build, and the Studio bundles this game hook from a local build. A shared source, a CI check that the copies match, and builds from each other's published releases would stop copies falling behind (0.3.11 missed three mod pack security fixes) [#56](https://github.com/coreydwillis/DCotE-Launcher/issues/56) |

## Accessibility

Track the first accessibility controls and manual checks in [#51](https://github.com/coreydwillis/DCotE-Launcher/issues/51).

An **Accessibility** page in the launcher, for the game's strongest visual effects. For each effect, you'll be able to
turn it off, lower its intensity, or show it in a different way, such as a colored edge or an on-screen icon instead
of a full-screen distortion.

| Status | Effect |
|---|---|
| 🔭 | Screen shake |
| 🔭 | Insanity effects: blurring, warping, and other distortions as sanity drops |
| 🔭 | Health effects: how the screen changes when you are hurt or bleeding |
| 🔭 | Flashes and other sudden bright screens |
| 🔭 | More effects as they're found in the game's shaders and scripts |

## macOS and Linux

We would like the launcher to support macOS and Linux, if possible.

Today the game, the fixes and the launcher are Windows programs. The fixes work inside the game's Direct3D 9 and
DirectInput code, and the launcher is a WinForms app on .NET Framework, so neither runs on another system without a
compatibility layer.

The plan is to build on what other decompilation and recompilation projects have done to bring older Windows and
console games to macOS and Linux:

| Status | Step |
|---|---|
| 🔭 | **Proton and Wine.** Test the game, the fixes and the launcher under Proton on Linux and the Steam Deck, and under Wine on macOS, and document what works [#54](https://github.com/coreydwillis/DCotE-Launcher/issues/54) |
| 🧪 | **Native launchers.** Previews for macOS (SwiftUI) and Linux (GTK 4 and libadwaita) find the game, check its version and show the pages and mod packs. See [platforms](../platforms/README.md) [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57) |
| 🔭 | **Settings and playing.** Changing settings, installing the fixes and starting the game from the macOS and Linux launchers. This comes once the decompilation and recompilation work has been evaluated [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57) |
| 🔭 | **Native graphics and input.** Learn from projects that translate or recompile old Direct3D games, and from their layers that map DirectX to Vulkan and Metal, to see what a native build of the fixes would need [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57) |
| 🔭 | **Mods everywhere.** Apply mod packs on every system with `dcotemod`, which DCoTE Mod Studio builds on .NET and can target macOS and Linux [#57](https://github.com/coreydwillis/DCotE-Launcher/issues/57) |

This is a long-term goal. If you have experience with decompilation or recompilation projects, or with running
Windows games on macOS and Linux, please open an
[issue](https://github.com/coreydwillis/DCotE-Launcher/issues/new/choose) or see
[CONTRIBUTING.md](../CONTRIBUTING.md).

## Related

- [Launcher issue tracker](https://github.com/coreydwillis/DCotE-Launcher/issues)
- [DCoTE Mod Studio roadmap](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/roadmap.md)
- [Development](development.md)
