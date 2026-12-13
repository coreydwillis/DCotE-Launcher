# Fix Guide: Display and Graphics

> Alt+Tab, frame rate, resolution, 4K menus, camera, brightness, film grain, and texture filtering.

Addresses are for the [GOG build](README.md#the-game-build). All code is in
[`src/asi/cochd.c`](../../src/asi/cochd.c).

## Hook Direct3D 9

Most of these fixes need the Direct3D device. Replace the exe's `d3d9.dll!Direct3DCreate9` import, then replace vtable
slots as each object is created:

| Object | Slot | Method | Used For |
|---|---|---|---|
| `IDirect3D9` | 16 | `CreateDevice` | Window mode, MSAA check, access to the device |
| `IDirect3DDevice9` | 16 | `Reset` | Alt+Tab |
| `IDirect3DDevice9` | 17 | `Present` | Frame rate, brightness |
| `IDirect3DDevice9` | 21 | `SetGammaRamp` | Brightness |
| `IDirect3DDevice9` | 65 | `SetTexture` | Video bars |
| `IDirect3DDevice9` | 69 | `SetSamplerState` | Anisotropic filtering |
| `IDirect3DDevice9` | 81, 83 | `DrawPrimitive`, `DrawPrimitiveUP` | Cursor, video bars |
| `IDirect3DDevice9` | 89, 92, 100 | `SetFVF`, `SetVertexShader`, `SetStreamSource` | Cursor, video bars |
| `IDirect3DDevice9` | 91, 106 | `CreateVertexShader`, `CreatePixelShader` | [Xbox lighting](lighting-and-sound.md#xbox-lighting) |
| `IDirect3DDevice9` | 94 | `SetVertexShaderConstantF` | Menu text width |

## Alt+Tab Crash

**Functions:** `adjust_params`, `place_window`, `Hook_Reset`. **Setting:** `[Display] Mode`.

### The Cause

In exclusive fullscreen, switching to another window loses the device. The game calls `Reset` without first releasing its
`D3DPOOL_DEFAULT` resources. Direct3D answers `D3DERR_INVALIDCALL`, and the game crashes.

### The Fix

Never create an exclusive device, so there is nothing to lose:

1. In `CreateDevice` and `Reset`, set `Windowed = TRUE` and `FullScreen_RefreshRateInHz = 0`.
2. Make the window borderless (`WS_POPUP`), and size it to the monitor. Direct3D scales the back buffer to it.
3. The game later resizes the window to the back buffer. Subclass its window procedure, and correct the position in
   `WM_WINDOWPOSCHANGING` and the style in `WM_STYLECHANGING`. Let it minimize.
4. The game still calls `Reset` each time the focus changes. If `TestCooperativeLevel` returns `D3D_OK` and the size,
   format, MSAA, and interval haven't changed, return `D3D_OK` without calling the real `Reset`.

Also check the MSAA level with `CheckDeviceMultiSampleType`, and turn MSAA off if the graphics card doesn't support it.
Otherwise, the device isn't created.

### Look Out For

- A windowed device ignores the gamma ramp. Without [the brightness fix](#brightness-and-screen-flashes), the in-game
  brightness setting and lightning flashes do nothing.
- If you create `D3DPOOL_DEFAULT` resources yourself, release them before a real `Reset`.

### Check It

`tools/live/alttab.ps1` switches away from the running game and back, then reports whether it's still running.

## Frame Rate

**Functions:** `limit_frame`, `choose_mode`, `set_display_refresh`. **Setting:** `[Display] FPSLimit` (up to 60).

### The Problem

Above 60 fps, scripts hang, doors get stuck, and the game can crash. The cause inside the game isn't known, so the fix is
a limit.

### The Fix

Wait in the `Present` hook, before you call the original:

1. Keep the time of the next frame from `QueryPerformanceCounter`. Add one period after each frame, instead of measuring
   from the last one, so small errors don't add up.
2. While more than 2 ms are left, sleep on a timer made with `CreateWaitableTimerExW` and
   `CREATE_WAITABLE_TIMER_HIGH_RESOLUTION` (`0x2`). Wake 1.2 ms early, and spin for the rest.
3. If a frame is more than two periods late, such as after loading, start over from now. Otherwise, the game runs too
   fast to catch up.

In fullscreen, the launcher also switches the monitor to 60 Hz with `ChangeDisplaySettingsEx` and `CDS_FULLSCREEN`, and
lets VSync set the pace. The switch can fail, and the rate can change later, so check the monitor's real rate when the
device is created and on `WM_DISPLAYCHANGE`. Turn the limiter off only at 60 Hz. Switch once at startup, before the device is created, and once at exit. A change in between
loses the device.

## Resolution

**Function:** `Hook_SHGetValueA`. **Setting:** `[Display] Resolution`.

The game reads `ScreenWidth`, `ScreenHeight`, and `RefreshRate` with `SHGetValueA` from
`HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings`. For a fixed resolution, write the registry values. To
always match the monitor, replace the exe's `SHLWAPI.dll!SHGetValueA` import and return the size you want for those names.

On screens wider than 4:3, also use the fixes for [menus](#menus-on-wide-and-4k-screens) and the
[camera aspect](#camera-aspect).

## Menus on Wide and 4K Screens

**Functions:** `patch_ui_layout`, `Hook_GuiDrawRect`, `Hook_GuiDrawText`, `patch_ui_rect_packing`.
**Based on:** [CoCFix](https://github.com/cerwym/CoCFix), for the 4:3 layout and text scale.

### The Problem

Menus stretch to the full width of a wide screen. Above 2,808 pixels wide, the inventory breaks: an off-screen panel
covers the health pulse and the body picture.

### The Cause

The menus are laid out across the whole back buffer. The function that draws a rectangle, at `0x4E1210`, stores each
corner as a signed 16-bit number in tenths of a pixel. The largest position is 3,276.7 pixels. The inventory also draws a
panel from the right edge out to 7/6 of the width, which reaches that limit at a width of 2,808. Past it, the number turns
negative, and the panel lands on the screen.

### Fix 1: Center the Menus in 4:3

Detour the two functions that draw menus, and convert the x positions:

```
band  = height * 4 / 3
scale = band / width
x'    = x * scale + (width - band) / 2
```

| Address | Function | First Bytes | Copy |
|---|---|---|---|
| `0x4E1210` | Draw rectangle: `cdecl (renderer, float rect[4], uv, ...)` | `83 EC 1C 53 8B 5C 24 28` | 8 |
| `0x4E0A50` | Draw text: `thiscall (renderer, id, float x, float y, ...)` | `8B 44 24 08 83 EC 14` | 7 |

- Change a copy of the rectangle, not the game's own.
- Leave full-width rectangles (`x0 <= 1` and `x1 >= width - 1`) alone. They are fades and backgrounds.
- Moving the text doesn't make it narrower. While the text function runs, also multiply the first value of vertex shader
  constant `c95` by `scale` in `SetVertexShaderConstantF`.

### Fix 2: Make Room in the 16-Bit Positions

Lower the 10 units per pixel until the width fits. The value is read in three places, and all must change together:

| Address | Original Bytes | Used For |
|---|---|---|
| `0x4E129A` | `F3 0F 10 05 70 AC 68 00` | Packing the corners |
| `0x4E1438` | `D9 05 70 AC 68 00` | Shader scale (`c95`) |
| `0x4E145C` | `D9 05 70 AC 68 00` | Shader scale (`c95`) |

Each instruction reads the constant `10.0` at `0x68AC70`. Point the last four bytes of each one to your own `float`:

```c
scale = 10.0f;
while (max(width, height) * scale > 30000.0f)   /* leaves room for panels past the edge */
    scale *= 0.5f;                              /* 5.0 at 3840 x 2160 */
```

Don't change the constant at `0x68AC70` itself. Text uses it too, with its own packing.

### What Didn't Work

- **Limiting the width to 2,808 pixels.** It avoids the problem, but 4K screens get a scaled picture.
- **Limiting the panel's position to 3,276 pixels.** This fixed the inventory up to 3,264 pixels wide, but not at native
  4K.

### Cursor and Videos

The cursor and videos aren't drawn by those two functions. Both are small quads with ready-made screen positions
(`D3DFVF_XYZRHW`) and no vertex shader. Find them in `DrawPrimitive` and `DrawPrimitiveUP`:

- Check that the call comes from the game's code, the quad has 8 vertices or fewer, and no vertex shader is set.
- **Narrower than half the screen:** the cursor. Move its left edge like the menus, and scale it from the top left corner
  by `height / 720`.
- **Wider:** a video, if its texture is dynamic or exactly 4:3 and isn't a render target. Fit it into the 4:3 band, and
  clear the two side bars to black. Everything else is a fade, so leave it alone.
- `DrawPrimitive` uses the game's vertex buffer. Put the original vertices back after you draw.

## Camera Aspect

**Function:** `patch_camera_aspect`. **Based on:** [CoCFix](https://github.com/cerwym/CoCFix).

The game passes a fixed aspect ratio of `1.3256` (`0x3FA9ACA5`) to `Camera::SetProjection` at `0x4347C0`, so the 3D
picture is stretched on wide screens.

Detour `0x4347C0`: `thiscall (float fov, float aspect)`. Check the first 18 bytes, and copy 6:

```
F3 0F 10 44 24 04 F3 0F 10 4C 24 08 83 EC 0C 56 8B F1
```

Replace `aspect` with `width / height`, but only when its bits are exactly `0x3FA9ACA5`, so any other aspect ratio stays.
The field of view is vertical, so a wider screen shows more at the sides.

## Field of View

**Function:** `patch_player_fov`. **Setting:** `[Enhancements] FovScale` (0.5 to 1.6).

The player camera sets its view through a small function at `0x4352C0`:

```
4352C0  8B 44 24 04        mov  eax,[esp+4]      ; field of view in degrees
4352C4  68 A5 AC A9 3F     push 3FA9ACA5h        ; aspect
4352C9  50                 push eax
4352CA  E8 F1 F4 FF FF     call 4347C0
4352CF  C2 04 00           ret  4
```

Detour it, and multiply the angle. Copy only the first 9 bytes, so the relative `call` stays where it is. Limit the
result to 179 degrees.

### Why Here

- The game has already chosen the angle and blended between walking, running, and crouching. Those keep their own values,
  so nothing is scaled twice.
- The original also stores the angle in the camera, and the game reads it again when the view distance changes. If only
  the projection is scaled, the view goes back to the original angle at that moment.

## Brightness and Screen Flashes

**Functions:** `Hook_SetGammaRamp`, `gamma_setup`, `apply_gamma`. **Setting:** `[Display] GameGamma`.

### The Cause

The game sets brightness, lightning, and shock flashes with `IDirect3DDevice9::SetGammaRamp`. Windows applies that only to
exclusive fullscreen devices.

### The Fix

Keep the ramp, and apply it yourself before each `Present`:

1. In `SetGammaRamp`, save the ramp. If it changes nothing (entry `i` is `i`), skip the rest.
2. Put it in a 256 x 1 `A8R8G8B8` texture. Use the high byte of each 16-bit entry.
3. Copy the back buffer to a render target texture with `StretchRect`.
4. Draw it back over the full screen with this `ps_2_0` shader:

```hlsl
sampler img : register(s0);
sampler lut : register(s1);
float4 main(float2 uv : TEXCOORD0) : COLOR {
    float3 c = tex2D(img, uv).rgb * (255.0 / 256.0) + 0.5 / 256.0;
    return float4(tex2D(lut, float2(c.r, 0.5)).r, tex2D(lut, float2(c.g, 0.5)).g, tex2D(lut, float2(c.b, 0.5)).b, 1);
}
```

### Look Out For

- The multiplication reads the center of each entry. Without it, rounding can pick the entry next to it.
- Use point filtering for both textures, and move the quad by half a pixel (`-0.5`), as Direct3D 9 needs.
- Save and restore the device state with a state block. Save the render target and depth buffer separately, because a
  state block doesn't include them.

## Film Grain

**Function:** `patch_film_grain`. **Setting:** `[Display] FilmGrain`.

One of the game's 15 post effects (`0x466040`) draws a 64 x 64 noise texture over the picture, and refills it with `rand()`
every frame (`0x45FF60`). It draws with a call at `0x4660E7` to `0x465AF0`.

Redirect that call. To hide the grain, return without drawing. The function takes five arguments and cleans up the stack:

```asm
    xor eax, eax
    ret 14h
```

To find the place by its bytes, search for this pattern, where `??` is any byte:

```
51 56 D9 6C 24 28 52 57 8B CB E8 ?? ?? ?? ?? 5F 5E 5B 59 C2 0C 00
```

The function it calls starts with `81 EC 6C 02 00 00`. The **No film effects** cheat is a different overlay. See
[Code Patches](mods-and-cheats.md#code-patches).

### Find Other Post Effects

Each effect is a class that draws through vtable slot 3 (`thiscall`, three arguments). `post_effect_vtables` in the source
lists all 15. With `[Debug] Log=1`, `PostEffectsOff` turns them off by bit, so you can see what each one does.
The [Accessibility](accessibility.md#view-distortion) page lowers four of them.

## Anisotropic Filtering

**Function:** `Hook_SetSamplerState`. **Setting:** `[Display] Anisotropy`.

With linear filtering, floors and walls seen at an angle are blurry. In `SetSamplerState`, when the game sets
`D3DSAMP_MINFILTER` to `D3DTEXF_LINEAR`, set `D3DSAMP_MAXANISOTROPY` to your level and change the filter to
`D3DTEXF_ANISOTROPIC`. Don't go above `MaxAnisotropy` in the device caps. Leave point filtering alone.

## Related

- [All fix guides](README.md)
- [Technical Notes](../technical-notes.md)
