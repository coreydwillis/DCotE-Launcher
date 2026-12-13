# Fix Guide: Lighting and Sound

> Lamp glow, Xbox lighting, the Xbox brightness curve, and speaker modes.

Addresses are for the [GOG build](README.md#the-game-build). Xbox lighting, the brightness
curve, and the speaker modes are adapted from [CoCFix](https://github.com/cerwym/CoCFix) by [cerwym](https://github.com/cerwym) (MIT). If you use them, keep its
[license notice](../../payload/licenses/CoCFix-MIT.txt).

## Lamp Glow

**Source:** [`src/asi/lamp_glow.h`](../../src/asi/lamp_glow.h) and [`corona_render.h`](../../src/asi/corona_render.h).
**Setting:** `[Enhancements] LampGlow`. **Test:** `tests/corona_render_test.c`.

Every lamp in the levels has a `CORONA` object with an intensity, a size, and a range. The PC version loads them but never
draws them. The calls that prepare and draw the glow pass, at `0x4714A3` and `0x471701`, weren't reached in any test run.

Don't call the game's glow pass yourself. Its textures aren't set up, and the game crashes in Direct3D.

Instead, draw your own glow:

1. Detour the corona setup at `0x51E580`. It finds the lamp's node and calls `0x51E560` for each render group.
2. Detour `0x51E560`. Remember each group with the corona's size (`+0x2C`) and range (`+0x30`). Both point to a property with
   its value at `+8`.
3. Replace the call at `0x46DE6E`, which draws each group in the scene. After the original call, draw a glow if the group is
   a remembered lamp.
4. Use the group's current intensity, the low 6 bits of the byte at `+0x39`. Scripts set it to 0 to turn a lamp off.

The glow is two additive sprites, both tested against the scene's depth. The wide one sits at the lamp's center. The small,
bright one is moved toward the camera by the lamp's radius, at most 60 cm, so the lamp's own glass doesn't hide it.

Lanterns at the mansion's gate have size 6. Wall lamps have 1.5 to 3, and get as little as half the brightness and a smaller
radius. At full brightness, their glass turns into a white ball.

### Look Out For

- Restore all Direct3D state after drawing, including the vertex stream. `DrawPrimitiveUP` clears it.
- Draw only when the render target is the size of the back buffer.
- A glow has no color in the game's data. Lamps are warm white, except those the levels name `BLUE_LIGHT_*` or `*_RED_*`. The
  names aren't in memory, so `corona_tint` knows these lamps by node number (property at `+0x40`), size, and range.
- Stoves and fireplaces have no `CORONA` object, so they don't glow.

## Xbox Lighting

**Source:** [`src/asi/xbox_lighting.h`](../../src/asi/xbox_lighting.h) and
[`xbox_lighting_sources.h`](../../src/asi/xbox_lighting_sources.h). **Setting:** `[Enhancements] Lighting`.

> **Scenery barely changes.** The replacement computes `1 - c0 * (1 - light map)`. The game sets `c0` for scenery at
> `0x4723CE`, from `LightmapsRamp` in the `Levels` settings, and that is 0.97 for every level. So dark areas get at most 3%
> brighter than with the PC shader, which ignores `c0`. A mod can set a lower `LightmapsRamp` for a stronger effect. The
> difference on characters and props still needs an in-game comparison
> ([#65](https://github.com/coreydwillis/DCotE-Launcher/issues/65)).

### Replace a Shader in Memory

The game loads compiled shaders by name from `Resources\PC\SHADERS`. To replace some without changing the files:

1. At startup, read the original `.pso` and `.vso` files you want to replace.
2. Hook `CreatePixelShader` and `CreateVertexShader`, slots 106 and 91 of the device.
3. Let the game create its shader, then read it back with `GetFunction`. This gives you its real size.
4. If the bytes match an original, create your own shader and return it instead. If anything fails, return the game's.

**Bytes alone don't identify a pixel shader.** Several character materials share the same compiled code, including the one
for glowing parts. Also hook the exe's file opens, and remember the last `.pso` each thread opened. Replace a shader only
when its name and bytes both match.

The game comes with `d3dx9_28.dll`, which has `D3DXAssembleShader` and `D3DXCompileShader`, so you don't need to ship a
compiler.

### What Is Replaced

| Files | Change |
|---|---|
| `BackgroundDiffuseLmap.pso`, `BackgroundDiffuseLmapDetail.pso` | Light maps blended by a strength value (`c0`, 0.97) |
| `SkinningBump_0.pso`, `SkinningBumpSpec_16.pso`, and their `_Damage` versions | Character lighting and highlights |
| `Movable_VertexLight_*.vso` | An extra `dot(c11, c11)` removed from the lighting of movable objects |

If you only want different shaders, put compiled ones in `mods\Resources\PC\SHADERS`. You don't need code. See
[Shaders](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/formats/shaders.md) in DCoTE Mod Studio's docs.

## Xbox Brightness Curve

**Source:** `gamma_remap_brightness` in [`src/asi/cochd.c`](../../src/asi/cochd.c).
**Setting:** `[Enhancements] Brightness`.

The in-game brightness has 11 steps, 0 to 10. Each is a gamma ramp:

```
PC:    255 * (i / 255) ^ (1 / (0.5 + step * 0.10))
Xbox:  255 * (i / 255) ^ (1 / (0.5 + step * 0.07))
```

In [`SetGammaRamp`](display-and-graphics.md#brightness-and-screen-flashes), compare the ramp with the 11 PC ramps. If every
entry is within 2 of one of them, and red, green, and blue are the same, use the Xbox ramp for that step. Pass any other
ramp through unchanged. It's a lightning flash or another effect.

## Speaker Modes

**Source:** `init_audio_profile` in [`src/asi/cochd.c`](../../src/asi/cochd.c). **Settings:** `[Audio] Surround` and
`Headphones`.

The game uses FMOD Ex 4.1.5. To choose a speaker layout, replace the exe's `fmodex.dll!FMOD_System_Init` import, and call
`FMOD_System_SetSpeakerMode` before the original:

| Mode | Value |
|---|---|
| Stereo | 2 |
| 5.1 | 4 |

For 5.1, check the result, because it can be refused:

1. Call the original `FMOD_System_Init`.
2. Read the number of output channels with `FMOD_System_GetSoftwareFormat`.
3. If it isn't 6, call `FMOD_System_Close`, select stereo, and initialize again.

### Look Out For

- Change only the main mixer. It's the call that returns to `0x438567`.
- The numbers belong to this FMOD version. Check that `FMOD_System_GetVersion` returns `0x00040105`.

## Related

- [All fix guides](README.md)
- [Display and Graphics](display-and-graphics.md)
