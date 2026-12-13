# Fix Guides

> How each fix was made, in enough detail to add it to your own mod or patch.

Each guide covers what goes wrong in the game, the cause, the exact place in the code, the change, how to check it, and
what to look out for. For a short overview of the launcher's parts, see [Technical Notes](../technical-notes.md).

## Guides

| Guide | Fixes |
|---|---|
| [Gameplay and Stability](gameplay-and-stability.md) | Bodies that fade too soon, a cutscene crash, loading screens, save slots that don't overwrite, the legal video, save notices, memory, crash reports |
| [Display and Graphics](display-and-graphics.md) | Alt+Tab crash, 60 fps limit, resolution, 4K menus, camera aspect, field of view, brightness, film grain, filtering |
| [Controls](controls.md) | Mouse look, default keys, reading the key bindings, controllers, analog walking, lean, and rumble |
| [Lighting and Sound](lighting-and-sound.md) | Lamp glow, Xbox lighting and brightness curve, 5.1 and stereo output |
| [Accessibility](accessibility.md) | Subtitle color, size, and background, screen shake, flashes, view distortion, and control drift |
| [Mods and Cheats](mods-and-cheats.md) | The `mods` folder, replacing the built-in settings, and cheat patches |

## Do You Need to Copy the Fix?

Often you don't. If your mod is a [mod pack](../mods.md), players who use the launcher already have every fix here.
Some can also be set by a mod:

- **Bodies after death:** add `mods\Settings\DCoTEBodyFade.ini`. See
  [Set It From a Mod](gameplay-and-stability.md#set-it-from-a-mod).
- **Settings built into the exe**, such as weapons, inventory, and AI: add `mods\Settings\<name>.xml`. See
  [Built-In Settings](mods-and-cheats.md#built-in-settings).

Copy a fix when you make your own hook, patcher, or launcher.

## The Game Build

All addresses are for the GOG 1.0 (A) `Engine\CoCMainWin32.exe`:

| Property | Value |
|---|---|
| Size | 2,961,408 bytes |
| SHA-1 | `84AD74871D8F1BCB3B647271E08963C7B24B48A6` |
| PE timestamp | `0x43F60CAC` |
| `SizeOfImage` | `0x4E4FB0` |
| Image base | `0x400000`, with no address randomization |
| Code (`.text`) | `0x401000` to `0x6274D5` |

The hash is for a file with the Large Address Aware bit cleared, which is how GOG ships it.

Guides use full addresses, such as `0x59BC05`. Some of the source uses offsets from the image base, such as `0x19BC05`.
To convert, add `0x400000`. In `.text`, `.rdata`, and the stored part of `.data`, the offset in the file is also the
address minus `0x400000`.

Other releases weren't checked. Their code can be at other addresses, so compare the bytes before you patch.

## How the Fixes Are Applied

The launcher doesn't edit the game's code on disk. `Engine\scripts\CoCHD.asi` is a 32-bit DLL that
[Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) loads through `Engine\dinput8.dll`. It patches the
game in memory from `DllMain`, before the game sets up its window, options, or Direct3D.

| Method | Use It For | Helper in `cochd.c` |
|---|---|---|
| Replace an import | Windows, Direct3D, DirectInput, and FMOD calls the exe makes | `patch_iat` |
| Replace a vtable slot | Methods of Direct3D and DirectInput objects | `patch_vtable` |
| Redirect a `call` | One call site, when other callers should keep the original | `put_call` |
| Detour a function | Every caller of a function. Copies the first instructions to a trampoline | `install_detour` |
| Change bytes or a pointer | A constant, an operand, or one instruction | `write_code` |

### Rules That Prevent Crashes

1. **Compare before you write.** Check the original bytes at every place a fix touches, and skip the whole fix if any
   differ. A half-installed fix is worse than none.
2. **Check the build** (timestamp and `SizeOfImage`) when a fix calls game functions or reads game structures by address.
3. **Copy whole instructions** into a trampoline. Relative calls and jumps can't be moved without fixing their target.
4. **Keep the calling convention.** Most game functions are `thiscall`. In C, declare the hook as `__fastcall` with an
   unused second parameter for `edx`.
5. **Call `FlushInstructionCache`** after you change code, and restore the page protection.
6. **Keep the DLL loaded.** The game's code points into it. `CoCHD.asi` pins itself with
   `GET_MODULE_HANDLE_EX_FLAG_PIN`.

### Combine Your Mod With the Launcher

Two hooks on the same place conflict. Because `CoCHD.asi` compares bytes, it skips a fix if your mod changed that place
first. If yours loads second, your own check should do the same. If you ship a separate `.asi`, turn off the matching
launcher setting or leave the fix to the launcher.

## Find and Check Things Yourself

- **Log:** set `[Debug] Log=1` in `Engine\scripts\CoCHD.ini`. `CoCHD.log` in the same folder lists each fix, whether it
  was installed, and the game's own debug text. Most `[Display]`, `[Mouse]`, and `[Pad]` changes in the `.ini` then apply
  while the game runs.
- **Crash address:** subtract `0x400000` from the address in a crash report to compare it with a map or a disassembler
  that starts at 0.
- **Assert text:** the exe still has its source file names and messages, such as `CoCScriptStore.cpp` and
  `CoCGSVMFunctions::VM_FUNCTION_...`. In a disassembler, follow the references to a message to find the function.
- **Disassemble a range** with the Visual Studio tools:

  ```powershell
  dumpbin /disasm /range:0x59B1D0,0x59B234 CoCMainWin32.exe
  ```

- **Level scripts, formats, and data:** see DCoTE Mod Studio's
  [documentation](https://github.com/coreydwillis/DCoTE-mods/tree/main/docs).

## Use the Code

The launcher's code is under the [PolyForm Noncommercial License](../../LICENSE), so read it before you copy code. Parts
adapted from [CoCFix](https://github.com/cerwym/CoCFix) are under MIT, and each guide names them. Keep the notices that
apply. [Credits](../../CREDITS.md) lists who worked on what.

## Related

- [Technical Notes](../technical-notes.md)
- [Development](../development.md)
- [CoCFix patch list](https://github.com/cerwym/CoCFix/blob/master/docs/PATCHES.md)
