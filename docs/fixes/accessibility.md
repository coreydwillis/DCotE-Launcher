# Fix Guide: Accessibility

> Subtitle color, size, and background, and the strength of shakes, flashes, distortion, and drifting controls.

Addresses are for the [GOG build](README.md#the-game-build). The code is in
[`src/asi/accessibility.h`](../../src/asi/accessibility.h).

**Function:** `patch_accessibility`. **Settings:** the `[Accessibility]` section of `CoCHD.ini`.

Each setting scales a value the game already uses. With the default settings, nothing is patched.

## Subtitles

The game draws every subtitle with one object. The text is at `+0x14`, the speaker's name at `+0x174`, the dark bar behind
the text at `+0x2D4`, and the bar behind the name at `+0x420`.

| Function | What it does |
|---|---|
| `0x4C43D0` | Copies the `SubTitles` settings into the object each time a level starts |
| `0x4C42C0` | Sets the colors for each step of the fade. The argument is a float: 0 is shown, 1 is gone |

| Offset | Setting | The game's value |
|---|---|---|
| `+0x988` | `CharacterHeight` | 0.04 of the screen |
| `+0x98C` | `MaxPanelOpacity` | 0.8 |
| `+0x990` | `MaxTextOpacity` | 0.6 |

### Size and Background

Replace the call to `0x4C43D0` at `0x4C4599`. Call the original, then multiply `+0x988` and set `+0x98C`. The original
writes fresh values each time, so the size doesn't grow from level to level. The bar follows the height of the text.

### Color

The game's text is white at 60% opacity. Its color is set in code, not in the settings:

1. Detour `0x4C42C0` and call the original first.
2. Work out the opacity as `(1 - argument) * [+0x990] * 255`, so lines still fade in and out.
3. Call the text's `SetColor`, slot 3 of its vtable (`thiscall`, one `0xAARRGGBB` argument).

Set `+0x990` to 1 as well, or the new color is see-through too.

## Screen Shake

`0x4D6840` updates one shake. It multiplies the shake's strength, the distance, and three curves, turns the camera by the
result, and sets the controller's vibration from the same numbers.

1. Replace the 10 bytes at `0x4D6A4B` (`movss xmm0, [ebx]` and `mulss xmm0, [esp+2Ch]`) with a call that does the same and
   multiplies by your strength. In the call, the stack offset is 4 higher. Don't change the flags: a jump after it uses
   them.
2. To keep the vibration, point the `mulss` at `0x4D6D37` to your own float: the original value at `0x689B5C` divided by
   your strength.

Use 0.0001 instead of 0, so step 2 doesn't divide by zero.

## White Flashes

`0x4BE5F0` blends the gamma ramp with a flash. The argument is a float: 0 is all flash, 1 is the normal picture. The byte at
`+0x70` is 255 for a white flash and 0 for a black one.

Detour it. For white flashes, pass `1 - (1 - argument) * strength`. The flash takes as long as before, so scripts that wait
for it aren't affected. Black flashes stay, because they can hide a change in the scene.

## View Distortion

Four [post effects](display-and-graphics.md#find-other-post-effects) are used only by insanity effects:

| Vtable | Effect |
|---|---|
| `0x632118` | Blurred Vision |
| `0x6320F0` | Camera Motion Blur |
| `0x6320BC` | Screen Distort |
| `0x632064` | Vertigo Blur |

Slot 4 of each vtable sets the strength (`0x4649C0`, `thiscall`, one float from 0 to 1). Replace it in these four, and
multiply the strength. At 0, the game skips the effect.

## Control Drift

`0x53E4E0` turns the directions of the player's controls (`thiscall`, a float angle, and 0 for the Control Rotate effect or 1
for dizziness). The angle is in degrees. Detour it and lower the angle.

Don't multiply the angle as it is. The game calls this every frame, and while Control Rotate is off, the angle is -360, a
whole turn. At 50% that would become -180, and the player would walk backward. Work out how far the angle is from
straight first (0 to 180), then multiply that.

## Check It

`tests\accessibility_test.c` runs these functions from your copy of the game with the patches in place, without starting the
game. See [Development](../development.md).

In the game, check subtitles in the opening scene, and shake in a scene with an explosion or an earthquake.

## Not Covered Yet

- Insanity effects that aren't post effects, such as hallucinations, sounds, and the Sanity Cell
- Black-and-white vision, and the effects when you're hurt or bleeding
- Muzzle flashes and flickering lights

## Related

- [Display and Graphics](display-and-graphics.md)
- [Use the launcher's Accessibility page](../launcher.md#accessibility)
