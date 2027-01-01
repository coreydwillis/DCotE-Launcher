# Technical Notes

> How the fixes work, for developers and anyone curious about the details.

The fixes patch the game in memory. Apart from the optional Large Address Aware bit, the game's exe stays unchanged.
Resolution and UI hooks check the expected instruction bytes before they patch anything.

To add a fix to your own mod, see the [Fix Guides](fixes/README.md). They cover the cause, addresses, and code of each one.

## Components

| File | What it is |
|---|---|
| `Engine\dinput8.dll` | [Ultimate ASI Loader](https://github.com/ThirteenAG/Ultimate-ASI-Loader) 7.7.0 by [ThirteenAG](https://github.com/ThirteenAG). Loads `Engine\scripts\*.asi` |
| `Engine\scripts\CoCHD.asi` and `.ini` | The launcher's own fixes, described below. Source in `src/asi/` |
| `Engine\DCotELauncher.exe` | The launcher |
| `Engine\CoCDCoTELauncher.exe` | Forwards GOG Galaxy's Settings entry to the launcher. The original is in `_DCoTELauncher_Backup` |
| `_DCoTELauncher\DCoTE-mods\dcotemod.exe` | DCoTE Mod Studio's command-line tool, for mod packs |

## Resolution

A hook on `SHGetValueA` answers the game's reads of `ScreenWidth`, `ScreenHeight` and `RefreshRate` under
`HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings` with the selected resolution. CoCHD remaps
GUI rectangles, text, and the cursor into a centered 4:3 band and changes the game's camera aspect constant to match the
back buffer. It also scales the cursor, and adds side bars to fullscreen 4:3 videos unless `[Display] PillarboxVideos=0`.

At 3840 x 2160, the right edge of the 4:3 band is x=3360. That can still overflow the rectangle renderer's
signed 16-bit fields at its original 10 units per pixel. CoCHD verifies and redirects the rectangle packer
and both matching shader scale calculations to a private multiplier. At 4K it uses 5 units per pixel.
The same path protects full-screen rectangles up to the dimensions of the back buffer. Text retains
its own coordinate and glyph scales.

## Field of View

`[Enhancements] FovScale` (0.5 to 1.6) multiplies the angle the player camera has chosen, after the game blends between
walking, running, and crouching. The game's own camera angles and transitions stay intact, and the aspect correction
still uses the size of the back buffer.

## Optional Lighting and Brightness

The **Xbox** lighting preset adapts the [CoCFix](https://github.com/cerwym/CoCFix) lightmap and character shader sources and its movable vertex lighting
adjustment. CoCHD identifies pixel shaders by their filename and verifies their bytecode against the stock files in
`Resources\PC\SHADERS`. The GOG specular, non-specular, and glow materials can share the same bytecode, so bytecode
alone cannot identify a character material. The profile keeps the glow shader and any pixel shader whose filename
cannot be confirmed. It also keeps the original if compilation or creation fails. The game supplies
`d3dx9_28.dll` to assemble and compile the replacements. With logging enabled, `CoCHD.log` lists the shaders used
and compiler errors.

The Xbox brightness curve is independent of the shaders. The gamma hook maps recognized PC brightness slider ramps
to the Xbox curve and passes other ramps through. The launcher normally emulates these ramps in its windowed device.

CoCFix reports that the GOG build already includes the blue-light and skybox shader fixes and the rain vertex correction,
so the launcher has no settings for them.

## Sound

FMOD Ex mixes all sound in software (`FMOD_SOFTWARE`, output through DirectSound).

The optional 5.1 mode adapts CoCFix's initialization path for the verified GOG mixer call and FMOD Ex 4.1.5.
It requests 5.1 before initialization, checks for six mixer channels, and attempts stereo fallback if needed.
The headphone profile requests stereo. The default profile leaves FMOD initialization to the game.

For audio troubleshooting, enable `Log=1` and `AudioTrace=1` in `[Debug]` in `CoCHD.ini` and restart the game.
`CoCHD.log` records FMOD sounds as they load, play, and stop. Match the sound and channel handles across entries.

## Fullscreen

The game always gets a windowed Direct3D 9 device, because the original crashes on Alt+Tab: it resets an exclusive
device without releasing its resources. **Fullscreen** pins a borderless window to the monitor and can
switch to a refresh rate for the selected cap. It restores the desktop rate on exit. At the 60 FPS default it prefers a
60 Hz mode, then a supported multiple. Above 60 FPS, it keeps the desktop rate if it can keep up, otherwise
it looks for a supported rate at the current desktop resolution. Device resets that would change nothing are skipped.

## Frame Rate

`IDirect3DDevice9::Present` waits on a high-resolution timer to enforce the selected cap, which starts at 60 FPS. If fullscreen VSync already
paces frames at the chosen rate, the limiter skips the additional wait.

The engine updates ten float clocks. At long elapsed times, rounding each frame’s addition can make scripts run early
or late. The hook carries the rounding remainder into the next tick without changing the save format. With a cap above
60 FPS, loose-object push damping uses `pow(0.95, elapsedSeconds * 60)`, including individual slow frames. The game’s
collision handling and its previous-displacement integration are still under investigation. The engine-level harness
checks clock accumulation and push damping independently of collision. In-game stairs, doors, and scripted transitions
remain open. [Verification checklist](troubleshooting.md#testing-higher-frame-rates)

## Gamma

The game sets brightness and screen flashes with `SetGammaRamp`, which only exclusive fullscreen devices honor.
`CoCHD.asi` keeps the ramp and applies it before `Present`: it copies the back buffer and draws it through a
256-entry lookup texture with a small `ps_2_0` pixel shader. `[Display] GameGamma=0` turns this off.

## Film Grain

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

While the pad walks, analog walking scales the movement speeds in the configuration (`MoveSpeedCrawl`, `Walk`, and
`Run`) by the tilt, and the movement code's four direction reads get the stick's share per axis instead of the keys'
1.0, with a 15 degree snap to straight. Measured: a 30 degree stick gives a 29.7 degree walking direction.

In menus, the d-pad sends the arrow keys and both sticks move the pointer. A sends Enter after the d-pad, and a click
after the pointer. Start sends Esc.

With `[Pad] AnalogLean=1`, tilting the left stick leans the player, and the tilt sets how far. `[Pad] LeanMode` chooses what turns the left stick into a lean control: `0` hold L3 (default), `1` click L3 to toggle, `2` hold the aim trigger (LT or L2).

`[Pad] BindA`, `BindB`, `BindX`, `BindY`, `BindLB`, `BindRB`, `BindR3`, `BindBack`, `BindDUp`, `BindDDown`, `BindDLeft` and `BindDRight` set what each button does: 0 none, 1 Action, 2 Crouch, 3 Reload, 4 Jump, 5 Quick heal, 6 Inventory, 7 Sneak, 8 Skip, 9 Holster, 10 Lean left, 11 Lean right, 12 Cycle weapons. The defaults are 1, 2, 3, 4, 5, 12, 7, 6, 8, 9, 10, 11. `RadialButton` (default 0, off) opens the weapon wheel while held: 1 A, 2 B, 3 X, 4 Y, 5 LB, 6 RB, 7 R3, 8 Back, 9 to 12 D-pad up, down, left, right. Letting go switches to the slot the right stick pointed at. Logic is in `src/asi/pad_bindings.h` and `src/asi/radial_menu.h` with tests in `tests/pad_bindings_test.c`; the ring is drawn in `display_hooks.h`.

`[Pad] Touchpad` is `0` (default, touchpad moves the mouse) or `1` (clicks on a half are sent as XInput buttons). `TouchpadLeft` (default 1, Back) and `TouchpadRight` (default 2, Start) pick the action: 0 none, 1 Back, 2 Start, 3 A, 4 B, 5 X, 6 Y, 7 LB, 8 RB, 9 L3, 10 R3, 11 to 14 D-pad up, down, left, right. The side is latched when the click starts, and the middle 10% does nothing. Logic is in `src/asi/touchpad_buttons.h` with tests in `tests/touchpad_buttons_test.c`.

`[Pad] GyroMode` turns on motion controls for DualShock 4 and DualSense (USB or Bluetooth; macOS and Linux use the matching `controller_gyro_mode`, `controller_gyro_sensitivity_percent` and `controller_gyro_invert` of DCotE Recomp): `0` off (default), `1` lean by tilting the pad sideways, `2` aim, `3` aim only while holding LT or L2. Only one mode runs at a time. `GyroSensitivity` (0.25 to 4) scales aim speed or how little tilt gives a full lean, and `GyroInvert=1` flips the lean direction. Gyro aim follows `InvertY`. Motion comes from the HID input report (DualShock 4 USB 0x01 and Bluetooth 0x11, DualSense USB 0x01 and Bluetooth 0x31; the short Bluetooth 0x01 reports carry no motion, so the pad must be in full report mode). Gyro values are raw signed 16-bit counts (about 16.4 per degree per second) and accelerometer about 8192 per g, uncalibrated. Parsing and integration live in `src/asi/gyro_motion.h` with tests in `tests/gyro_motion_test.c`. Stick lean wins over gyro lean while it is active. Axis signs are unconfirmed on real hardware, so `GyroInvert` and the controller debug log help testers.

## Mods Folder

`CoCHD.asi` hooks the exe's `CreateFileA` and `GetFileAttributesA`, the D3DX texture loaders and FMOD's sound loading,
so a file in `<game>\mods\X` is read in place of `<game>\X`. Before the game starts, it also writes each
`mods\Settings\<name>.xml` over the matching XML in the exe's memory. The folder layout and the settings XML addresses
follow [DCoTEHook](https://github.com/sucklead/DCoTEHook) by [sucklead](https://github.com/sucklead). No code was copied.

## ReShade

ReShade is the 32-bit `Engine\d3d9.dll`, which the game loads instead of the one in Windows. `CoCHD.asi` works on top of
it, so ReShade's effects come after the in-game brightness. The launcher turns ReShade off by renaming the file to
`d3d9.dll.off`. Effects go to `Engine\reshade-shaders`, and presets go next to the exe. `_DCoTELauncher\ReShade-files.txt`
lists what the launcher added, for **Remove** and the uninstaller. A copy of ReShade you installed yourself is left in
place.

## Bodies After Death

`src/asi/body_fade.h` hooks the GOG build's death fade and the separate timer that removes combat corpses. It holds each
body for the chosen time (`[Game] BodyFadeSeconds`), then lets the original fade play. A mod's
`mods\Settings\DCoTEBodyFade.ini` overrides the launcher's value.

## Cheats

`src/asi/cheats.h` changes script bytes as the game reads the stock GOG level archives, and tags in the settings XML in
memory. It checks the original bytes first and skips anything that doesn't match.

## Crash Reports

When the game crashes, `CoCHD.asi` writes the exception, display, and memory details to a text file in `Engine\crashes`.
`[Debug] CrashDump=1` adds a `.dmp` file beside it.

## Game Options

`Documents\Bethesda\Call of Cthulhu\Options\Configuration.Data` holds the key bindings in a table of 17-byte
records. Its position varies (`0x16A`, `0x17A`, and `0x1AA` have been seen), so the launcher and the hook find it by the
actions' text ids. Each
record has a `u32` index, a `u8` device (0 mouse, 1 keyboard), a `u32` DirectInput code, `u32` trigger flags, and a `u32`
text id. Invert mouse is the `u32` at `0x35`, and subtitles the `u32` at `0x45` (1 is on). The launcher
changes only these two settings and the device and code of a binding.

The game's default bindings are a table of 29 such records at `0x642298`. The game copies it into its options at the start
and when the player resets them, then loads the saved ones. The hook changes five keys in that table, so new players
start with the Modern layout. A table it doesn't know is left alone.

## Registry

The launcher writes `VideoModeSet`, `ScreenWidth`, `ScreenHeight`, `RefreshRate`, `MultisampleMode`,
`ActivateSubtitles`, `Language`, and `Executable` under
`HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings`, and `Adapter` if it's missing. The setup adds an Apps entry under `HKCU\...\Uninstall\DCoTELauncher` (and migrates any older `CoCDCotEHDPatch` entry).

`ActivateSubtitles` is a request: on 1, the game turns subtitles on in `Configuration.Data` and writes 2. It never turns
them off from the registry, so the launcher also writes the option itself.

## Related

- [Fix Guides](fixes/README.md)
- [Development](development.md)
- [Troubleshooting](troubleshooting.md#find-crash-reports-and-logs)
