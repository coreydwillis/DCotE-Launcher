# Fix Guide: Gameplay and Stability

> Bodies after death, the cutscene crash, loading screens, save names, the legal video, save notices, memory, and crash reports.

Addresses are for the [GOG build](README.md#the-game-build).

## Bodies After Death

**Source:** [`src/asi/body_fade.h`](../../src/asi/body_fade.h). **Setting:** `[Game] BodyFadeSeconds`.

### The Problem

Bodies fade and disappear about five seconds after death. The time isn't in any settings file. `BloodSettings` only
controls blood marks.

### The Cause

Three separate paths remove a body. A fix that handles only one leaves some bodies disappearing early.

| Path | Where | What It Does |
|---|---|---|
| Death animation | Call at `0x59BC05` to `0x59B1D0` | A note in the animation starts a fade for what's left of five seconds since the death |
| Script | Call at `0x5BC86E` to `0x59B210` | The script function `StartDeathFade` starts a five-second fade and returns `5.0`. The script waits that long, then calls `DeactivateCharacter` |
| Cleanup timer | `0x596610`, called at `0x5CA12F` | Each frame, compares the game's tick with a deadline set at death. When it passes, sets a flag that removes the character, even if it never faded |

Both fades go through one controller:

| Address | Function |
|---|---|
| `0x4CB660` | Returns the controller |
| `0x4CB480` | Starts a fade: `thiscall (name, target alpha, seconds)` |
| `0x4CB3E0` | Updates all fades. Called each frame at `0x4B3402` |
| `0x4CB620` | Clears all fades. Called at `0x58DD0C` and `0x58DE6E` |
| `0x478940` | Finds a character by name: `cdecl (name)` |
| `0x5C9BB0` | Finds a character by index: `thiscall (registry, index)` |
| `0x5C99F0` | Deactivates a character: `thiscall (registry, index)` |

The controller has 16 slots of `0x54` bytes. The byte at `0x54 + slot * 0x54` says whether a slot is in use. When all 16
are in use, a new fade is dropped.

The data the fix reads:

| Location | Value |
|---|---|
| `0x8A6788` | Game clock, `float` seconds |
| `0x8AAE10` | Character registry, 50 characters of `0x1CC` bytes |
| Character `+0x01` | Name |
| Character `+0x44` | Number that tells a new character in the same slot from the old one |
| Character `+0x4C` | `1`: remove this character |
| Character `+0x1A0` | Pointer to the death state |
| Death state `+0x00` | `1`: dead |
| Death state `+0x08` | Cleanup deadline, 64-bit ticks |
| Death state `+0x10` | Time of death on the game clock, `float` |

### The Fix

Don't change the five-second values. The script path waits for the returned `5.0`, so a longer value would hold up the
story. Instead, keep a list of bodies, and start the original fade later.

Redirect these seven calls. Check all seven before you change any:

| Address | Original Bytes | New Behavior |
|---|---|---|
| `0x59BC05` | `E8 C6 F5 FF FF` | Add the body to the list instead of fading it |
| `0x5BC86E` | `E8 9D E9 FD FF` | Add the body, marked as scripted, and return `5.0` right away so the script continues |
| `0x5B575B` | `E8 90 42 01 00` | If the body is on the list as scripted, remember the index and return `1`. Otherwise, deactivate it as usual |
| `0x5CA12F` | `E8 DC C4 FC FF` | Run the original update. If it just set the remove flag on a dead character, add the body to the list and clear the flag |
| `0x4B3402` | `E8 D9 7F 01 00` | Run the original update, then process the list |
| `0x58DD0C` | `E8 0F D9 F3 FF` | Clear the list, then run the original |
| `0x58DE6E` | `E8 AD D7 F3 FF` | Clear the list, then run the original |

Each frame, for each body on the list:

1. Find the character by name. If the pointer or the number at `+0x44` changed, drop the entry. The slot was reused.
2. Wait until the chosen time after death. For a scripted death, count from the script's call.
3. Wait for a free fade slot, then start the original fade: `0x4CB480(controller, name, 0.0, 5.0)`.
4. Five seconds later, mark the entry as finished. For a scripted body, make the deactivation call you held back. Other
   bodies go with the next cleanup check, because the flag is no longer cleared.

Keep the finished entry until the character is gone. Otherwise, the cleanup adds the same death again.

### What Didn't Work

- **Reversing the fade from a level script.** Bodies still faded early, in combat and in scripted deaths.
- **Delaying only the two fades.** Scripted bodies stayed, but bodies from ordinary fights still disappeared. The log
  showed their fades on hold, which led to the separate cleanup timer.

### Look Out For

- The registry has room for 50 characters. The launcher tracks up to 64 deaths at once. When the list is full, bodies
  behave as in the original game.
- With **Never fade**, a body keeps its place in the registry until the level changes.

### Check It

In `01_HOUSE`, Police1 and Police6 fade by script, Police2 dies in a scripted animation without a script fade, and
ordinary fights use the cleanup timer. With `Log=1`, look for `bodies: holding`, `bodies: deferred combat cleanup`, and
`bodies: fading`. `tests/body_fade_test.c` checks the timing without the game.

### Set It From a Mod

A mod doesn't need code for this. Add `mods\Settings\DCoTEBodyFade.ini`, which overrides the player's launcher setting:

```ini
[Bodies]
KeepSeconds=300
```

Use `-1` for the original game, `0` for never, or `60`, `300`, or `900` seconds. Other values are ignored.

## Cutscene Crash in GetExperienceFloat

**Source:** [`src/asi/script_fixes.h`](../../src/asi/script_fixes.h). **Setting:** always on.

### The Problem

Skipping a cutscene can crash the game with an access violation at `0x5B60E8`
([#63](https://github.com/coreydwillis/DCotE-Launcher/issues/63)).

### The Cause

The script function `GetExperienceFloat` looks up a character, then reads from it without checking that it was found:

```
5B60E3  E8 08 AD FF FF        call 5B0DF0           ; find the character, 0 if it's missing
5B60E8  8B 80 7C 01 00 00     mov  eax,[eax+17Ch]   ; its experience state: crashes when eax is 0
5B60EE  55                    push ebp
5B60EF  6A 02                 push 2
5B60F1  8B C8                 mov  ecx,eax
5B60F3  E8 38 48 FE FF        call 59A930           ; find the value
5B60F8  B9 54 A5 8A 00        mov  ecx,8AA554h
5B60FD  8B E8                 mov  ebp,eax          ; 0 here makes the function return 0.0
```

The code after `0x5B60F8` already handles a value that isn't found. It returns `0.0` to the script.

### The Fix

Replace the six bytes at `0x5B60E8` with a `call` and a `nop`. The new code makes the same read, and jumps to
`0x5B60F8` with `eax = 0` if the character or its state is missing:

```asm
    test eax, eax
    jz   missing
    mov  eax, [eax+17Ch]
    test eax, eax
    jz   missing
    ret
missing:
    add  esp, 4          ; drop the return address
    jmp  5B60F8h         ; eax is 0
```

The jump skips the two `push` instructions and the call that removes them, so the stack stays balanced.

### Status

`tests/body_fade_test.c` checks all three cases. The scene from the crash report isn't known, so the fix isn't confirmed
in the game yet.

### SetVisibility

`SetVisibility` at `0x5BBEA0` has the same mistake, and crashed at `0x5BBF1E`:

```
5BBF19  E8 D2 4E FF FF        call 5B0DF0           ; find the character, 0 if it's missing
5BBF1E  80 78 41 00           cmp  byte [eax+41h],0 ; crashes when eax is 0
5BBF22  75 15                 jne  5BBF39           ; change its visibility
5BBF24  ...                                         ; return 0 to the script
```

Replace the six bytes at `0x5BBF1E` with a `call` and a `nop`. Continue at `0x5BBF24` if the character is missing or the
byte is 0, and at `0x5BBF39` otherwise.

Most other script functions that look up a character don't check it either. Fix one when a crash report points to it, and
only if the function has a way to return nothing.

### Combat Positions

**Test:** `tests/game_fixes_test.c`.

A level has its combat positions, such as cover, in `Development\<LEVEL>.AI3`. These levels have no such file:
`01_HOUSE`, the three parts of `02_STREETS_ONE`, `06_REFINERY_EXPLOSION`,
`06_REFINERY_PT5`, and `09_REEF`. A character that a mod adds and turns on the player can crash the game in them.

When a character starts to fight, `0x5A6720` asks `GetWaypointsInRange` at `0x5C00A0` for the positions near it. The character
is in no zone, so the zone is -1. The function checks the zone, but the failed check only writes a message in a debug build:

```
5C00E5  3B FA                 cmp  edi,edx          ; the zone, the number of zones
5C00E7  72 17                 jb   5C0100
5C00E9  68 57 01 00 00        push 157h             ; the message of the debug build, then go on
...
5C0120  5F                    pop  edi              ; the end of the function
```

It then reads a zone before the start of an empty list, and crashes at `0x5C7390`.

Replace the `push` at `0x5C00E9` with a jump to new code. It writes an empty set to the result at `[esp+1Ch]`, puts the result in
`ebx`, and jumps to `0x5C0120`. The set has 16 words of bits, then the values 8 and 512. The game already handles a search
that finds nothing: the character goes straight to its target.

### Attackers and Threats

**Test:** `tests/game_fixes_test.c`.

Each character keeps two lists with room for 8 entries: who attacks it, and which melee threats are near. The checks for a full
list do nothing in the released game. When a ninth character joins in, the game overwrites other values and can crash.

| Function | List | What a ninth entry did |
|---|---|---|
| `0x592930` | Attackers, from `+18h`, 20 bytes each | With no free place, the number of the place is -1. It wrote to `+4` through `+14h` |
| `0x592D40` | Threats, from `+C0h`, 4 bytes each | It wrote over the count at `+E0h`. The next one was written far outside the list |

At `0x592971`, jump to new code that returns when `eax` is -1. At `0x592D4C`, jump to new code that returns when the count is 8.
An attacker's place is free again a moment after its last attack, and the game counts the threats anew each time, so nothing is
lost for long.

The game's limit of 50 characters in a level stays.

## Loading Screens

**Source:** [`src/asi/loading_screens.h`](../../src/asi/loading_screens.h). **Setting:** `[Game] LoadingScreenTime`.
**Test:** `tests/game_fixes_test.c`.

### The Problem

On a fast drive, the hints on loading screens disappear before you can read them
([#61](https://github.com/coreydwillis/DCotE-Launcher/issues/61)).

### The Cause

The loading screen draws on its own thread. `0x4B6D50` shows the first hint after 1.5 seconds, then the next one every
`EngagingScreenDisplayTime` seconds (8.5 in `settings.xml`). The game keeps a hint up for at least half that time, but only
after one has appeared. A level that loads in less than 1.5 seconds never shows any.

The game builds its status label and its localized tip separately. An autosave can change the status to Saving while a
loading screen is still up. In that state the draw routine at 0x4B6500 still draws the picture and the status label,
but skips the tip and chapter text. A longer reading pause alone can therefore leave the player looking at the same
picture without its caption. The chapter layout also hides the first picture when it has a chapter title. Advancing to
the next tip bypasses that check.

| Address | What It Is |
|---|---|
| `0x79CCB4` | 1 while the screen is up |
| `0x79CCAC` | The number of hint pages |
| `0x79CC98` | Seconds since the screen appeared |
| `0x79CCA0` | When the next hint is due |
| `0x79CCA4` | The earliest time the screen can close |
| `0x79CC94` | 1 = no more hints |

### The Fix

Detour `0x4B4C80`, which the game calls when the level is ready. If its argument is 0 and the screen has hints, wait there
until the chosen time has passed or the player presses a button. The other thread keeps drawing. Set `0x79CCA0` to 0 to show
the next hint. Before you call the original, set `0x79CC94` to 1 and `0x79CCA4` to 0, so it doesn't add its own wait.

On the render thread, intercept the draw call at 0x4B7633 after the status label has been updated. Pass the hint-visible
argument to the original draw during the reading pause. The game still owns the save flag, the visible status label,
and translation lookup. With extended loading screens enabled, the branch at 0x4B657C also lets the first page draw its
picture alongside the chapter title. The game still checks for a current page and a ready texture. The engine-level test
covers the original save behavior and rendering the first and later cards during the reading pause.

### Look Out For

- If the argument is 1 and there are hints, the game leaves the screen up and calls the function again. Don't wait then.
- Look at the window's messages while you wait. After five seconds without that, Windows shows the game as not responding.
- Drop the keys pressed during the wait. They could skip the cutscene that follows.

## Save Slots That Don't Overwrite

**Source:** `Hook_GetTimeFormatA` in [`src/asi/cochd.c`](../../src/asi/cochd.c). **Setting:** `[Game] SaveTime24h`.

### The Problem

When Windows uses a 12-hour clock, saving over a full slot leaves the old save in place. The slot then has two folders.

### The Cause

A save is a folder named `<chapter> <date> <time>` in `Documents\Bethesda\Call of Cthulhu`. The time comes from
`GetTimeFormatA` in the player's own format. With `h:mm:ss tt`, the game doesn't remove the old folder. With `H:mm:ss`, it
does. The part of the game that fails wasn't traced.

### The Fix

Replace the exe's `KERNEL32.dll!GetTimeFormatA` import, and use a fixed format. The game uses this function only for save
names:

```c
if (fmt || (flags & (TIME_NOMINUTESORSECONDS | TIME_NOSECONDS)))
    return real_GetTimeFormatA(lcid, flags, t, fmt, out, size);
return real_GetTimeFormatA(lcid, 0, t, "H:mm:ss", out, size);
```

Save names are limited to 63 characters, so the shorter time also leaves more room. Existing saves keep their names.

### Without a Hook

Set the Windows long time format to `H:mm:ss`.

## Skippable Legal Video

**Source:** `patch_legal_skip` in [`src/asi/cochd.c`](../../src/asi/cochd.c). **Setting:** `[Game] AllowLegalSkip`.
**Based on:** [CoCFix](https://github.com/cerwym/CoCFix).

The list of startup videos is in the `settings` XML built into the exe. The first one uses a tag that blocks skipping. At
`0x6459B5`, replace:

```xml
<VideoNoSkip>legal.xmv</VideoNoSkip>
```

with this, padded with spaces to the same 36 characters:

```xml
<Video>legal.xmv</Video>
```

Make the change before the game reads the XML, and only if the text appears exactly once. If you already replace the
`settings` XML, change the tag in your copy instead. See [Built-In Settings](mods-and-cheats.md#built-in-settings).

To skip a video completely, the launcher moves its file out of the video folder. The game continues when a startup video
is missing.

## Save Notices That Cover the Slots

**Source:** `Hook_OpenSaveNotice` in [`src/asi/cochd.c`](../../src/asi/cochd.c). **Setting:** `[Game] SaveNoticePlacement`.
**Based on:** [CoCFix](https://github.com/cerwym/CoCFix).

The short message shown while saving opens on top of the save slots. Detour the function that opens it, at `0x41F5D0`
(`81 EC 0C 02 00 00`, six bytes, `thiscall` with one argument). Before you call the original, check the text id in the
dialog and move its top edge:

| Location | Value |
|---|---|
| Dialog `+0xAFC` | Text id. Change only `0xF94`, `0xF95`, `0xF9D`, and `0xFA1` |
| Dialog `+0x8D8` | Top edge, `float` from 0 to 1 |
| Pointer at `0x6C8590` | Current menu |
| Menu `+0x258` | Position of the lowest slot |
| Menu `+0x240` | Position of the menu's header |

The new top edge is `0.80`, or just below the last slot (`+0.04`) if that's lower. If there's no room below (over `0.85`),
it goes above the header (`header - 0.12`).

## Large Address Aware

**Source:** `SetLargeAddressAware` in [`src/common/Game.cs`](../../src/common/Game.cs).
**Setting:** **Compatibility > Large Address Aware**.

A 32-bit program gets 2 GB of address space. Large textures can use that up and crash the game. With one bit in the
exe's header, 64-bit Windows gives it 4 GB.

1. Read the `u32` at file offset `0x3C`. It's the position of the PE header.
2. At that position plus `0x16`, set bit `0x20` of the `u16` (`0x010F` becomes `0x012F` in the GOG exe).

This is the only change the launcher makes to the exe on disk. Keep a backup of the original. To compare hashes, clear
the bit first.

## Single CPU Core

**Source:** `DllMain` in [`src/asi/cochd.c`](../../src/asi/cochd.c). **Setting:** `[Enhancements] SingleCore`.

A workaround for repeated crashes that other fixes don't solve. It limits the game to the first core it may use:

```c
GetProcessAffinityMask(GetCurrentProcess(), &process_mask, &system_mask);
SetProcessAffinityMask(GetCurrentProcess(), process_mask & (~process_mask + 1));
```

It can lower performance, so it's off by default.

## Crash Reports

**Source:** `crash_filter`, `crash_stack`, and `write_crash_files` in [`src/asi/cochd.c`](../../src/asi/cochd.c).
**Settings:** `[Debug] CrashReport` and `CrashDump`.

Set your own handler with `SetUnhandledExceptionFilter`. The game may set one later, so also replace that import in the
exe: save the game's handler, and call it after yours.

Two details make the reports useful:

- **The stack.** The crash address is often in a shared helper. List the values near `esp` that point into the exe's
  code. They are likely return addresses, and they show what led to the crash. Some are leftovers.
- **The game's debug text.** Scripts print their file names through `OutputDebugStringA`. Replace that import and keep the
  last lines, and the report shows which script ran last.

## Related

- [All fix guides](README.md)
- [Bodies after death in DCoTE Mod Studio's research notes](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/research.md#bodies-after-death)
