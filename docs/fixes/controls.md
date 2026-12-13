# Fix Guide: Controls

> Mouse look, default keys, key bindings, controllers, analog walking, lean, and rumble.

Addresses are for the [GOG build](README.md#the-game-build). Unless noted, the code is in
[`src/asi/cochd.c`](../../src/asi/cochd.c).

## Mouse Look

**Functions:** `patch_mouse`, `update_mouse`. **Settings:** `[Mouse]`.

### The Problem

The mouse is far too fast for modern mice, even at the lowest in-game setting, and moves in coarse steps. The same
movement also turns the view further when the frame rate is lower.

### The Cause

The look code at `0x54C140` turns the view each frame by:

```
radians = counts / 65535 * slider * RotateSpeed * (frame time * 60)
```

`slider` is 0 to 2.0, and `RotateSpeed` is 400. At the middle setting, one mouse count turns the view 0.35 degrees.

Mouse counts already measure the full movement since the last frame. Multiplying them by the frame time makes a longer
frame count for more.

### Fix 1: The Same Turn at Any Frame Rate

```
54C213  6A 08                 push 8
54C215  E8 26 BB F6 FF        call 4B7D40        ; the game's timers
54C21A  8B C8                 mov  ecx,eax
54C21C  E8 0F B9 F6 FF        call 4B7B30        ; frame time of timer 8
54C221  D8 0D 50 E7 62 00     fmul [62E750]      ; 60.0
54C227  D9 5C 24 08           fstp [esp+8]
```

Replace the six bytes at `0x54C221` so that the result is always 1:

```
DD D8     fstp st(0)     ; drop the frame time
D9 E8     fld1           ; use 1.0
90 90     nop, nop
```

### Fix 2: An Exact Sensitivity

The game scales the four look directions by 1/65535, stored at `0x641804`. These instructions read it:

| Address | Bytes | Direction (Offset in the Options Object) |
|---|---|---|
| `0x4B5713` | `D8 0D 04 18 64 00` | Vertical, `+0x14` |
| `0x4B5749` | `D8 0D 04 18 64 00` | Vertical, `+0x18` |
| `0x4B577F` | `D8 0D 04 18 64 00` | Horizontal, `+0x1C` |
| `0x4B57B5` | `D8 0D 04 18 64 00` | Horizontal, `+0x20` |

Point the last four bytes of each to your own `float`, one for vertical and one for horizontal. Don't change `0x641804`
itself.

For a sensitivity on the scale used by Counter-Strike and other shooters, 0.022 degrees per count, calculate:

```
value = sensitivity * 0.022 * pi / 180 / (slider * RotateSpeed)
```

| Value | Where |
|---|---|
| In-game mouse slider | `int` from 0 to 10 at `0x6E508C`. `slider = value / 10 * 2` |
| `RotateSpeed` | `float` at `0x799368` |

Calculate it again each frame, because the player can move the slider. Dividing by the slider cancels it out. At 0, the
game multiplies by zero, so the mouse can't turn the view.

### Check It

Measured in the game: the original turns 0.3497 degrees per count. With the fix at sensitivity 2.0, 1,000 counts turn the
view 44.00 degrees at both 60 and 30 fps. `tools/live/measure.ps1` repeats the test.

Four similar instructions, starting at `0x4B562F`, scale the walking directions by 1/32767. Changing them has no effect
on speed, because the movement code normalizes the direction.

## Default Keys

**Source:** [`src/asi/key_bindings.h`](../../src/asi/key_bindings.h), and `patch_default_keys` in `cochd.c`.

The game's default keys are a table of 29 records at `0x642298`. The game copies it into its options at startup and when
the player resets them, then loads the saved keys over it. If you change the table from `DllMain`, new players get your
layout and saved keys stay as they are.

Each record has 17 bytes:

| Offset | Type | Value |
|---|---|---|
| `+0` | `u32` | Index |
| `+4` | `u8` | Device: 0 mouse, 1 keyboard |
| `+5` | `u32` | DirectInput code |
| `+9` | `u32` | Trigger flags |
| `+13` | `u32` | Text id of the action |

The launcher's Modern (WASD) layout changes five codes:

| Action | Text Id | Record | Original | Modern |
|---|---|---|---|---|
| Move backward | 401 | `0x6422A9` | `0x2D` (X) | `0x1F` (S) |
| Action | 418 | `0x6422DC` | `0x1F` (S) | `0x21` (F) |
| Look strafe | 595 | `0x6423DB` | `0x21` (F) | `0x2F` (V) |
| Inventory | 586 | `0x642375` | `0x17` (I) | `0x0F` (Tab) |
| Hide or show weapon | 605 | `0x6422ED` | `0x2C` (Z) | `0x2D` (X) |

Find the records by text id, and check that all five have the original key before you change any. The table is in
read-only memory, so use `VirtualProtect`.

## Read the Player's Key Bindings

**Source:** [`src/asi/key_bindings.h`](../../src/asi/key_bindings.h), and
[`src/common/GameOptions.cs`](../../src/common/GameOptions.cs) in C#.

`Documents\Bethesda\Call of Cthulhu\Options\Configuration.Data` starts with a `u32` file size and the `u32` `0x87654321`.
The bindings use the same 17-byte records.

**Don't use a fixed offset.** The table's position depends on what the game saved before it. `0x16A`, `0x17A`, and `0x1AA`
have been seen. Look for a run of records with a device of 2 or less, an index below 256, and a text id you know. The
launcher needs at least nine known actions in a row.

When you write the file, change only the device and code of a record. The size stays the same.

## Controllers

**Functions:** `Hook_DIGetDeviceState`, `pad_compute`, `pad_mouse`. **Settings:** `[Pad]`.

The PC version has no controller support. Instead of adding new input to the game, add the controller to the keyboard and
mouse input it already reads:

1. Replace the exe's `DINPUT8.dll!DirectInput8Create` import, then slot 3 (`CreateDevice`) of the result.
2. Replace slot 9 (`GetDeviceState`) of the first device. The keyboard and mouse share one vtable, so this covers both.
3. Tell them apart by size: 256 bytes is the keyboard, and 16 or 20 bytes is the mouse.
4. After the original call, add the keys and mouse movement for the controller's state. If the call failed, the game isn't
   in front, so add nothing.

Use the player's [key bindings](#read-the-players-key-bindings) to choose which key each button presses. Then, changed
keys also work with the controller.

**Right stick:** convert degrees per second to mouse counts by dividing by the radians per count from
[Fix 2](#fix-2-an-exact-sensitivity). Keep the fraction for the next poll, or slow movement is lost. The game's **Invert
mouse** option also turns these counts around. It's on when the `int` at `+0x1C` of the game settings is 1, as read by
`0x41CB20`. Turn the stick's vertical counts around once more in that case.

**Play or menu:** the buttons need different jobs in menus. The look code runs while the player has control. Replace its
vtable entry (`0x54C140`), and note the time of each call. The game is in play if that was under 300 ms ago and timer 8
isn't paused. The timers are at `0x79CCE8`, 20 bytes each, starting at `+0x0C`. The paused flag is at `+0x0C` in each one.

PlayStation controllers are read through HID. [`src/asi/sony_pad.h`](../../src/asi/sony_pad.h) converts the USB and
Bluetooth reports of a DualShock 4 or DualSense to an XInput state, and doesn't depend on the game.

## Analog Walking

**Functions:** `set_walk_speed`, `patch_walk_direction`. **Setting:** `[Pad] AnalogWalk`.

A key always walks at full speed, in one of eight directions. Two changes add the rest.

### Speed

The movement speeds are `float` values in the game's configuration at `0x7991C8`. While the stick is tilted, multiply them
by the tilt:

| Offset | Speed | Value |
|---|---|---|
| `+0x5B8` | Crawl | 180 |
| `+0x5BC` | Walk | 380 |
| `+0x5C0` | Run | 560 |
| `+0x5C4` | Not identified | |

Remember the originals, and restore them when the stick is released. If a value isn't the one you wrote, the game
reloaded it, so take it as the new original.

### Direction

The movement code at `0x54D4D0` reads four directions, each 0 or 1 with keys. Redirect the four reads, and return the
stick's share instead when the value isn't 0:

| Address | Reads |
|---|---|
| `0x54D4EF` | Forward: `call 544EF0`, then `movss xmm0,[eax+4]`. Replace both, 10 bytes |
| `0x54D4FF` | Backward: `call 544EF0`, then `movss xmm0,[eax+8]`. Replace both, 10 bytes |
| `0x54D516` | Sideways: `call 542C60`. Returns on the FPU stack |
| `0x54D526` | Sideways: `call 542CD0`. Returns on the FPU stack |

Set the larger axis to 1 and the other to the ratio between them. Within 15 degrees of an axis, snap to it, so the player
can walk straight.

Measured in the game: a stick held at 30 degrees walks at 29.7 degrees.

## Analog Lean

**Function:** `Hook_LeanSmoother`. **Setting:** `[Pad] AnalogLean`.
**Based on:** [CoCFix](https://github.com/cerwym/CoCFix).

Redirect the call at `0x53E2C5` (`E8 A6 8C 0D 00`) to the function at `0x616F70`, which animates the lean. Before you call
the original, write the stick's tilt (-1 to 1) to the object's `+0x18` (target) and `+0x90`.

Write it only when the target is already in the same direction. The game then still decides whether the player can lean.

## Rumble

**Source:** [`src/asi/pad_rumble.h`](../../src/asi/pad_rumble.h). **Setting:** `[Pad] Rumble`.
**Based on:** [CoCFix](https://github.com/cerwym/CoCFix).

The Xbox version's rumble is still in the PC exe. Only the last step, sending it to the controller, is missing. Detour the
two functions that set the motors:

| Address | Motor | Bytes to Copy |
|---|---|---|
| `0x4CD870` | Right | `66 8B 44 24 04 66 89 41 02` |
| `0x4CD880` | Left | `66 8B 44 24 04 66 89 01` |

Both are `thiscall` with the strength as the argument, and the object is laid out like `XINPUT_VIBRATION`.

- Ignore calls from `0x4CC900` to `0x4CCD00` and `0x475700` to `0x475900`. They load effects, and nothing should shake yet.
- Several effects can run at once. Record each object's values, and send the strongest of each motor to `XInputSetState`.
- Copy the values instead of keeping the pointer. The object may be gone in the next frame.
- Drop an effect that wasn't updated for two seconds, and stop the motors when the game loses focus or closes.

## Related

- [All fix guides](README.md)
- [Controllers](../controller.md)
