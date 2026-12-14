# Credits

The people and projects the launcher is built on, and the licenses that apply to their work.

## Corey Willis

[Corey Willis](https://github.com/coreydwillis) maintains the Dark Corners of the Earth Launcher and develops its features and fixes.

## BockwurstWilly

The launcher is based on the [CoC DCotE HD Patch](https://github.com/BockwurstWilly/CoC-DCotE-HD-Patch) by [BockwurstWilly](https://github.com/BockwurstWilly). BockwurstWilly created the original patch, launcher, and setup, including the fixes for resolution, fullscreen, frame rate, brightness, film grain, mouse look, and controllers.

The original is licensed under PolyForm Noncommercial 1.0.0. The [launcher license notice](https://github.com/coreydwillis/DCotE-Launcher/blob/main/LICENSE) includes its required notice.

```
Required Notice: Copyright 2026 BockwurstWilly (https://github.com/BockwurstWilly)
```

## ThirteenAG

[ThirteenAG](https://github.com/ThirteenAG) makes the loader that brings the fixes into the game.

| Project | License | Used For |
|---|---|---|
| [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) 7.7.0 | MIT | `Engine\dinput8.dll`, unchanged. Loads the fixes into the game. |

## DCoTE Mod Studio

[DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods) (MIT) provides:

- `dcotemod.exe`, which applies mod packs that change level scripts
- `src/common/ModPacks.cs` and `MiniJson.cs`, the mod pack reader

`dcotemod.exe` includes [DCoTETools](https://github.com/sucklead/DCoTETools) by [sucklead](https://github.com/sucklead), the [.NET runtime](https://github.com/dotnet/runtime) and [Roslyn](https://github.com/dotnet/roslyn), and the audio libraries [NAudio](https://github.com/naudio/NAudio), [NVorbis](https://github.com/NVorbis/NVorbis), [OggVorbisEncoder](https://github.com/SteveLillis/.NET-Ogg-Vorbis-Encoder), and [libvorbis](https://xiph.org/vorbis/). Their licenses are listed in the [third-party notices](https://github.com/coreydwillis/DCotE-Launcher/blob/main/THIRD-PARTY.txt). See [DCoTE Mod Studio's credits](https://github.com/coreydwillis/DCoTE-mods/blob/main/CREDITS.md) for details.

## Alyx-ML and NightSightProductions

The macOS and Linux launchers run the game with [DCoTE Recomp](https://github.com/coreydwillis/DCotE-Recomp-macOS), a fork of [Alyx-ML's native macOS version](https://github.com/Alyx-ML/Call-of-Cthulhu-Dark-Corners-of-the-Earth-MacOS-Metal). It's built on Recomp-Framework by NightSightProductions, which is licensed under MIT. Alyx-ML's own parts, `CoC-Recomp` and `MTSR`, have no license yet. On Linux, it uses [DXVK](https://github.com/doitsujin/dxvk) for Direct3D (zlib license) and [SDL](https://www.libsdl.org/) (zlib license). The license texts of the other code it includes are in the app.

## innoextract

The macOS and Linux launchers take the game out of GOG's offline backup installer with [innoextract](https://constexpr.org/innoextract/) 1.9 by Daniel Scharrer (zlib license), built with changes from its repository for newer libraries.

## CoCFix

[CoCFix](https://github.com/cerwym/CoCFix) by [cerwym](https://github.com/cerwym) is licensed under MIT. The launcher uses its work in these areas:

- **Adapted code** - The Xbox lighting shaders and vertex lighting, the Xbox brightness curve, 5.1 output, and audio tracing.
- **Research and reference** - The centered 4:3 UI, text scaling, camera aspect, and inventory fixes in `src/asi/cochd.c`, controller rumble, analog lean, the skippable legal video, the save notice, and the script offsets behind the **Cheats** page.

Its license notice is installed at `_HDPatch\licenses\CoCFix-MIT.txt`.

## sucklead

[sucklead](https://github.com/sucklead) did much of the reverse engineering that modding the game depends on.

| Project | License | Used For |
|---|---|---|
| [DCoTETools](https://github.com/sucklead/DCoTETools) | MIT | Inside `dcotemod.exe`: the script compiler and decompiler. |
| [DCoTEPatch](https://github.com/sucklead/DCoTEPatch) | Reference | Original cheat options and research on level scripts and executable settings. |
| [DCoTEHook](https://github.com/sucklead/DCoTEHook) | MIT | Reference only. `CoCHD.asi` uses its `mods` folder layout and its table of settings locations. No code is copied. |

## Works With

The launcher links to these and sets up the copies you download. None of their files are included.

- [ReShade](https://reshade.me) by [crosire](https://github.com/crosire) - Post-processing effects.
- [qUINT](https://github.com/martymcmodding/qUINT) by Pascal Gilcher - ReShade effects.
- [Nostalgy ReShade](https://www.nexusmods.com/callofcthulhudarkcornersoftheearth/mods/12) by Losk333 - ReShade preset for this game.
- [Volání Cthulhu: Český Dabing](https://www.moddb.com/mods/voln-cthulhu-esk-dabing-czech-dubbing) by Vodníčkové, with Czech direction, translation and audio production by Matyáš Bernard Vojtíšek. The launcher imports the user's own download of the fan dub.

## References

- The [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Call_of_Cthulhu:_Dark_Corners_of_the_Earth) community - Notes on Alt+Tab, the frame rate, and known bugs.
- The original Xbox manual, on the [Internet Archive](https://archive.org) - The default controller layout.

## The Game

Call of Cthulhu: Dark Corners of the Earth was developed by Headfirst Productions and published by Bethesda Softworks. Call of Cthulhu is a registered trademark of Chaosium Inc. This project contains no game files. It works with the copy you own.
