# Troubleshooting

> Known issues, what to try when something goes wrong, and how to report a problem.

## Known Issues

Launcher issues that are still being worked on:

- **Skipping an in-game cutscene can crash the game.** Version 0.4.10 adds a fix for one cause.
  ([#63](https://github.com/coreydwillis/DCotE-Launcher/issues/63))
- **Xbox lighting can look the same as PC lighting.** ([#65](https://github.com/coreydwillis/DCotE-Launcher/issues/65))
- **Loading screens can pass too quickly to read.** ([#61](https://github.com/coreydwillis/DCotE-Launcher/issues/61))
- **Invert mouse also inverts the controller camera.** ([#72](https://github.com/coreydwillis/DCotE-Launcher/issues/72))
- **The game window can't be moved in Window mode.** Choose a resolution smaller than your monitor to see its title bar.
  ([#73](https://github.com/coreydwillis/DCotE-Launcher/issues/73))

Bugs in the original game that can still crash it or stop your progress:

- **Chapter 3** - Hoggs' bookcase.
- **Newspaper office** - Avoid the room with the hanged man.
- **Old saves** - Saves made while the game ran above 60 fps can carry bugs. Try an earlier save.

## The Launcher Is Gone After a GOG Galaxy Repair

**Verify / Repair** restores the original launcher and exe. Run `DCotELauncher_Setup.exe` again and select **Update**.
Your settings are kept.

## The Setup Says the Game Version Is Unknown

The launcher needs the GOG release and is tested with version 1.0(A). The setup also accepts versions that are compatible
but untested. Other versions can't be installed.

## The Picture Looks Gray in Fog

Lower the brightness a little in the game's own menu.

## Gunshots Distort or Dialogue Drops Out

This can happen when **5.1 surround** is used without physical surround speakers. On the **Sound** page, select **Speakers
(default)** or **Headphones (stereo)**, then restart the game.

## The Controller Does Nothing

- On the launcher's **Controller** page, check that **Use controller** is on and that the launcher finds your controller.
- If an Xbox controller is also connected, it's used first. Disconnect it to use a PlayStation controller.

## Key Bindings Don't Show

The game creates its options file the first time it runs. Start the game once, then open the launcher again.

## Texture Pack and ReShade

- **An archive can't be unpacked.** Check that the download has finished. On Windows 10, the launcher may need
  [7-Zip](https://www.7-zip.org) for Sharp Corners. Install it, or unpack the archive yourself and use **Choose folder**.
- **The main menu or diary has no background.** Sharp Corners causes this above 2560 x 1440. Choose a lower resolution.
- **The game crashes with Sharp Corners.** Check that **Compatibility > Large Address Aware** is on.
- **An effect is grayed out.** Its file hasn't been added. On the **ReShade** page, add the download that contains it.
- **Another program's d3d9.dll is in the Engine folder.** Tools such as dgVoodoo and DXVK use the same file name as
  ReShade. Remove that tool first.

## Mod Packs

- **A pack has no effect.** Some packs take effect only in a new game or when a level starts. The pack's details say if it
  needs a new game.
- **The launcher needs dcotemod.exe.** Run the setup again to reinstall it.
- **A pack can't be read.** The pack is damaged or incomplete. Ask its author for a new copy.

## Find Crash Reports and Logs

When the game crashes, the launcher writes a report to `Engine\crashes` in the game folder. The setting is
**Compatibility > Crash reports**, and it's on by default.

For other problems in the game, turn on the log:

1. Open `Engine\scripts\CoCHD.ini` in a text editor.
2. Under `[Debug]`, set `Log=1`.
3. Start the game and reproduce the problem. The log is `Engine\scripts\CoCHD.log`.
4. Set `Log=0` again when you're done.

Logs can contain folder names from your PC. Look through files before you share them.

## Report a Problem

[Open a bug report](https://github.com/coreydwillis/DCotE-Launcher/issues/new?template=bug_report.yml). For problems with
making mods, use [DCoTE Mod Studio's issues](https://github.com/coreydwillis/DCoTE-mods/issues). See
[Contributing](../CONTRIBUTING.md) for details.

## Related

- [Getting Started](getting-started.md)
- [Technical Notes](technical-notes.md)
