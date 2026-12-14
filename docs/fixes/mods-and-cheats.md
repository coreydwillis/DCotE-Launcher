# Fix Guide: Mods and Cheats

> The `mods` folder, replacing the settings built into the exe, and the cheat patches.

Addresses are for the [GOG build](README.md#the-game-build).

## Load Files From a Mods Folder

**Source:** the mod packs section of [`src/asi/cochd.c`](../../src/asi/cochd.c). **Based on:** the folder layout of
[DCoTEHook](https://github.com/sucklead/DCoTEHook) by [sucklead](https://github.com/sucklead).

The game opens its files with paths such as `..\Scripts\01_house.bat`. To read `mods\Scripts\01_house.bat` instead,
replace these imports, and change the path when the file exists in `mods`:

| Function | Why It's Needed |
|---|---|
| `CreateFileA` | Most files |
| `CreateFileW` | Shaders |
| `GetFileAttributesA` | Checks whether a file exists |
| `FindFirstFileA` | File sizes. See below |
| The `d3dx9_28.dll` texture loaders | Menu pictures. The DLL opens the file itself, so the exe's `CreateFileA` isn't used |
| `fmodex.dll!FMOD_System_CreateSound` | Sounds. FMOD also opens its own files |

Redirect only reads of existing files. Paths that start with `..\` are relative to the game folder. Menu pictures also use
plain paths such as `MainMenu/EngagingScreens/x.dds`.

### Larger Script Files Crash Without FindFirstFileA

The game gets the size of a level's script file from `FindFirstFileA`, then reads the file that `CreateFileA` opens. If
only the second one is redirected, a larger file is cut to the original's size. The scripts at its end are then read from
past the buffer, and the game crashes. Redirect both, but leave searches with `*` or `?` alone.

## Built-In Settings

**Source:** `mod_xmls` and `import_mod_xmls` in [`src/asi/cochd.c`](../../src/asi/cochd.c). The locations are from
DCoTEHook.

Weapons, inventory, AI, music, and the game's main settings are XML text inside the exe. `mod_xmls` lists all 25 with
their offsets from the image base. For example, `settings` is at `0x6425F0`.

To replace one, write over it in memory before the game starts:

- The game stores each text's length after it. Your text can't be longer than the original. Fill the rest with lines of
  spaces, with a line break at least every 1,000 characters.
- Never leave a line without any character. A line with only a space or a carriage return is fine.
- Check the stored length and the name of the first element before you write. If they don't match, it's another build.

With the launcher, put the file in `mods\Settings\<name>.xml`. No code is needed. The launcher
takes care of the line breaks.

### Why Line Breaks Matter

The line reader at `0x421A70` copies each line into 1024 bytes on the stack. It only checks the length with an assert, which
does nothing in the released game. One long run of spaces overwrites the stack, and the game closes at start with
`0xC0000409` at `0x47C695`. A line without any character returns the same result as the end of the text, so the game skips
the rest of the settings.

The parser at `0x421C50` has a limit too. The characters between two tags go into 256 bytes, without line ends and comments
but with spaces, also after the last tag. 128 of them before a tag stop the game. So the launcher fills the free space with an
XML comment, in lines, and refuses a text that the parser can't read.

`tests/game_fixes_test.c` shows this with the game's own reader and parser.

## Cheats

**Source:** [`src/asi/cheats.h`](../../src/asi/cheats.h) and [`weapon_switch.h`](../../src/asi/weapon_switch.h).
**Based on:** offsets from [DCoTEPatch](https://github.com/sucklead/DCoTEPatch) and
[CoCFix](https://github.com/cerwym/CoCFix).

### Settings

These change one value in the `settings` XML:

| Setting in `[Cheats]` | Element | Value |
|---|---|---|
| `GodMode` | `GodMode` | 1 |
| `DebugMenu` | `AllowDebugMenu` | 1 |
| `DevContinue` | `ReleaseMode` | 0 |
| `StartInFlyMode` | `StartInFlyMode` in `WindowsFlyMode` | 1 |
| `ReachArm` | `UseReachArm` | 1 |
| `PickStartMap` | `GameStartLevel` in `StartupLoading` | Empty |

When you search for an element, skip XML comments, which can contain examples of it.

### Code Patches

| Setting in `[Cheats]` | Address | Original | New |
|---|---|---|---|
| `InfiniteAmmo` | `0x42A5A7` | `89 32 75 28` | `90 90 75 28`. The lower count isn't stored |
| `UnlockAllContent` | `0x4AD496` | `68 78 14 64 00` | `68 C0 13 64 00`. Reads `StartWithBlackScreen`, which is 1, instead of `AllContentUnlocked` |

### Level Scripts

Some cheats are numbers in the compiled scripts in `Scripts\*.bat`. In these places, the compiled code has a whole number
as `02` and four bytes, or a decimal number as `01` and four bytes.

| Setting in `[Cheats]` | Where | Change |
|---|---|---|
| `UnlockDifficulty`, `UnlockCinematics`, `GiveAllWeapons` | Three numbers, 5 bytes apart, in `generalprelevelsetup.hfs` of each level | 0 to 1 |
| `DoubleEscapeTime` | Seven numbers, 10 bytes apart, from byte 604,310 of `10_air_filled_tunnels.bat` | 22, 25, 20, 20, 20, 20, and 35 seconds, doubled |
| `ExtendedEndMovie` | Byte 3,790 of `misc01_city_of_dreams_03.bat` | 0 to 1 |

`cheat_scripts` lists the offset and file size for each level. The launcher doesn't change the files. It hooks `ReadFile`
and changes the bytes as the game reads them. If you make a mod, it's easier to change the script itself in
[DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods).

The offsets are only for the original files. A rebuilt file moves them. For `GiveAllWeapons`, the launcher finds the script
by name in the rebuilt file, and compares the whole script with a known hash before it changes it.

## Related

- [All fix guides](README.md)
- [Mods](../mods.md)
- [Script bundles](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/formats/script-bundle.md) and
  [compiled scripts](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/formats/script-bin.md) in DCoTE Mod
  Studio's docs
