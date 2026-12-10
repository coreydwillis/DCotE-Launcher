# Technical notes

> How the fixes work, and every file and setting the launcher touches.

Everything happens in memory. Apart from the optional Large Address Aware bit, the game's exe stays unchanged.
Resolution and UI hooks validate the expected instruction bytes at the supported game's code locations before patching.

## Components

| File | What it is |
|---|---|
| `Engine\dinput8.dll` | ThirteenAG's Ultimate ASI Loader 7.7.0. Loads `Engine\scripts\*.asi` |
| `Engine\scripts\CoCHD.asi` and `.ini` | The launcher's own fixes, described below. Source in `src/asi/` |
| `Engine\DCotELauncher.exe` | The launcher |
| `Engine\CoCDCoTELauncher.exe` | Forwards GOG Galaxy's Settings entry to the launcher. The original is in `_HDPatch_Backup` |
| `_HDPatch\DCoTE-mods\dcotemod.exe` | DCoTE Mod Studio's command-line tool, for mod packs |

## Resolution

A hook on `SHGetValueA` answers the game's reads of `ScreenWidth`, `ScreenHeight` and `RefreshRate` under
`HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings` with the selected resolution, without the old
3264-pixel cap. CoCHD remaps GUI rectangles, text and the cursor into a centered 4:3 band and changes the game's
camera aspect constant to match the actual back buffer. It also scales and repositions the cursor, and can
pillarbox fullscreen 4:3 videos with `[Display] PillarboxVideos=1`.

At 3840×2160 the right edge of the 4:3 band is x=3360. That can still overflow the rectangle renderer's
signed 16-bit fields at its original 10 units per pixel. CoCHD verifies and redirects the rectangle packer
and both matching shader scale calculations to a private multiplier. At 4K it uses 5 units per pixel.
The same path protects full-screen rectangles up to the dimensions of the back buffer. Text retains
its own coordinate and glyph scales.

## Optional lighting and brightness

The **Xbox** lighting preset adapts CoCFix's lightmap and character shader sources and its movable vertex lighting
adjustment. CoCHD identifies pixel shaders by their filename and verifies their bytecode against the stock files in
`Resources\PC\SHADERS`. The GOG specular, non-specular and glow materials can share the same bytecode, so bytecode
alone cannot identify a character material. The profile keeps the glow shader and any pixel shader whose filename
cannot be confirmed. It also keeps the original if compilation or creation fails. The game supplies
`d3dx9_28.dll` to assemble and compile the replacements. With logging enabled, `CoCHD.log` lists the shaders used
and compiler errors.

The Xbox brightness curve is independent of the shaders. The gamma hook maps recognized PC brightness slider ramps
to the Xbox curve and passes other ramps through. The launcher normally emulates these ramps in its windowed device.

CoCFix reports that GOG already includes the blue-light and skybox shader fixes and the rain vertex correction.
The launcher targets that GOG build, so there are no duplicate toggles for those fixes.

## Sound output and diagnostics

The optional 5.1 mode adapts CoCFix's initialization path for the verified GOG mixer call and FMOD Ex 4.1.5.
It requests 5.1 before initialization, checks for six mixer channels, and attempts stereo fallback if needed.
The default option leaves FMOD initialization to the game. Six mixer channels confirm the selected software mix.

For audio troubleshooting, enable `Log=1` and `AudioTrace=1` in `[Debug]` in `CoCHD.ini` and restart the game.
`CoCHD.log` records FMOD sounds as they load, play, and stop. Match the sound and channel handles across entries.

## Fullscreen

The game always gets a windowed Direct3D 9 device, because the original crashes on Alt+Tab: it resets an exclusive
device without releasing its resources. **Fullscreen** is a borderless window pinned to the monitor plus a one-time
switch to 60 Hz, which goes back to the desktop rate when the game exits. Needless resets are skipped.

## Frame rate

`IDirect3DDevice9::Present` waits on a high-resolution timer to keep the game at 60 fps. In fullscreen with VSync, the
monitor's 60 Hz does it. Above 60 fps, the game's scripts hang.

## Gamma

The game sets brightness and screen flashes with `SetGammaRamp`, which only exclusive fullscreen devices honour.
`CoCHD.asi` keeps the ramp and applies it before `Present`: it copies the back buffer and draws it through a
256-entry lookup texture with a small `ps_2_0` pixel shader. `[Display] GameGamma=0` turns this off.

## Film grain

A post effect draws a 64 x 64 noise texture, refilled with `rand()` every frame, over the picture, stronger and with
scratches in cutscenes. With `[Display] FilmGrain=0`, its draw call is skipped.

## Mouse

The look code multiplies mouse movement by the frame time (`fmul [60.0]` on the frame delta). That becomes `fld1`, so
each count turns the same angle at any frame rate. The four look scales (1/65535) point to the launcher's own values:

```
radians per count = sensitivity x 0.022 degrees, divided by the in-game slider x RotateSpeed
```

Measured in the game at 4K: the original turns 0.3497 degrees per count. With the fix at sensitivity 2.0, 1000 counts
turn 44.00 degrees at both 60 and 30 fps. Without it, the same movement turns twice as far at 30 fps.

## Controller

XInput (`xinput1_4`, `1_3` or `9_1_0`) is read in the game's own DirectInput polls. Buttons and the left stick become
the keys and mouse buttons bound in `Configuration.Data`, and the right stick becomes mouse counts through the look
scale.

PlayStation pads are read directly: a watcher thread finds a DualShock 4 or DualSense among the HID devices (Sony
`054C`, products `05C4`, `09CC`, `0BA0`, `0CE6` and `0DF2`), and a reader thread turns its USB or Bluetooth input
reports into an XInput state. `src/asi/sony_pad.h` holds the parser, and `tests/sony_parse_test.ps1` tests it
offline.

While the pad walks, analog walking scales the movement speeds in the configuration (`MoveSpeedCrawl`, `Walk` and
`Run`) by the tilt, and the movement code's four direction reads get the stick's share per axis instead of the keys'
1.0, with a 15 degree snap to straight. Measured: a 30 degree stick gives a 29.7 degree walking direction.

In menus (when the game timer is paused or the look controller is idle) both sticks move the pointer, A clicks, and B
or Start press Esc.

## Mods folder

`CoCHD.asi` hooks the exe's `CreateFileA` and `GetFileAttributesA`, the D3DX texture loaders and FMOD's sound loading,
so a file in `<game>\mods\X` is read in place of `<game>\X`. Before the game starts, it also writes each
`mods\Settings\<name>.xml` over the matching XML in the exe's memory. The folder layout and the settings XML addresses
follow sucklead's DCoTEHook; no code was copied.

## Sound

FMOD Ex mixes all sound in software (`FMOD_SOFTWARE`, output through DirectSound). `CoCHD.asi` only logs it.

## Game options

`Documents\Bethesda\Call of Cthulhu\Options\Configuration.Data` holds the key bindings in a table of 17-byte
records. The table usually starts at `0x16A` or `0x17A`, so the launcher finds it by the actions' text ids. Each record has a `u32` index, a `u8` device (0 mouse, 1 keyboard), a `u32` DirectInput code, `u32` trigger flags and a `u32`
text id. Invert mouse is the `u32` at `0x35`. The launcher changes only the device, the code and the invert flag.

## Registry

The launcher writes `MultisampleMode`, `ActivateSubtitles`, `Language`, `ScreenWidth` and `ScreenHeight` under
`HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings`, the same values the original launcher writes. The
setup adds an Apps entry under `HKCU\...\Uninstall\CoCDCotEHDPatch`.

## Related

- [Development](development.md)
- [Troubleshooting](troubleshooting.md#turn-on-the-diagnostic-log)
