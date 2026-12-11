# Troubleshooting

> Known game bugs, what to try when something goes wrong, and how to report a problem.

## The launcher or fixes are gone after a GOG Galaxy repair

GOG Galaxy's **Verify / Repair** restores the original launcher and exe. Run `DCotELauncher_Setup.exe` again and select
**Update**. Your settings are kept.

## The setup says the game version is unknown

Setup checks for required byte patterns in `CoCMainWin32.exe`. The tested build is GOG 1.0(A).
Compatible but untested builds install with a warning. The UI and camera hooks also check the instructions
at their expected locations at game startup and skip hooks whose instructions differ.

## The picture looks grey or washed out in fog

The in-game brightness option works again with the launcher. Lower it a little in the game's menu.

## The game crashes or hangs in a known place

These are bugs in the original game, and the launcher can't fix all of them:

- **Chapter 3, Hoggs' bookcase**, and the **newspaper office** (avoid the room with the hanged man).
- Saves made while the game ran above 60 fps can carry bugs with them. The launcher keeps the game at 60 fps, but an
  old save may still be affected. Try an earlier save.

## Gunshots distort or dialogue drops out with 5.1 enabled

The game can distort loud effects or omit dialogue when **5.1 surround** is selected on stereo speakers or
headphones, even if Windows reports surround support. In **Sound**, select **Speakers (default)** for stereo
speakers or **Headphones (stereo)** for headphones, then restart the game.

## The controller does nothing

- Check that **Use controller** is on, on the launcher's **Controller** page. The status line says whether a pad is
  connected.
- If an Xbox (XInput) pad is connected, it is used before a PlayStation pad. Tools such as Steam Input or
  DS4Windows show a PlayStation pad as an Xbox pad, which works too.

## Key bindings don't show in the launcher

The game creates its options file the first time it runs. Start the game once, then open the launcher again.

## Mods

- **A pack has no effect.** Some packs take effect only in a new game or when a level starts. The pack's details say
  so.
- **The launcher says it needs dcotemod.exe.** Packs that change level scripts, props or text need it. Run the setup
  again to reinstall it.
- **A pack can't be read.** Its `modpack.json` is broken or the pack is incomplete. Ask its author for a new copy.

## Turn on the diagnostic log

When **Compatibility → Crash reports** is enabled, look in `Engine\crashes` for the local report. To include a
memory dump, enable **Crash minidumps** before reproducing a problem. Review files before sharing them.

In `Engine\scripts\CoCHD.ini`, set:

```ini
[Debug]
Log=1
```

The fixes then write `Engine\scripts\CoCHD.log`. Turn it off again afterwards.

## Report a problem

Open an [issue](https://github.com/coreydwillis/DCotE-Launcher/issues/new/choose) and include your Windows
version, the launcher version from **About**, your game version, and `CoCHD.log` if you made one. For problems with
making mods, use [DCoTE Mod Studio's issues](https://github.com/coreydwillis/DCoTE-mods/issues).

## Related

- [Getting started](getting-started.md)
- [Technical notes](technical-notes.md)
