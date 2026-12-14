# Troubleshooting

> Known issues, what to try when something goes wrong, and how to report a problem.

## Known Issues

Launcher issues that are still being worked on:

- **Skipping an in-game cutscene can crash the game.** Version 0.4.10 adds a fix for one cause.
  ([#63](https://github.com/coreydwillis/DCotE-Launcher/issues/63))
- **Xbox lighting barely changes the scenery.** The game's own settings make the difference 3% at most. Look at characters
  and props instead. ([#65](https://github.com/coreydwillis/DCotE-Launcher/issues/65))

Bugs in the original game that can still crash it or stop your progress:

- **Chapter 3** - Hoggs' bookcase.
- **Newspaper office** - Avoid the room with the hanged man.
- **Old saves** - Saves made while the game ran above 60 fps can carry bugs. Try an earlier save.

<a id="testing-experimental-frame-rates"></a>

## Testing higher frame rates

Run each scene first at **60 FPS**, then at **120 FPS**. To check that the engine actually exceeds 60 FPS, use Window or Borderless window with VSync off and close any external frame limiter. Set `Log=1` under `[Debug]` in `Engine/scripts/CoCHD.ini` and check measured FPS in `Engine/scripts/CoCHD.log`. Start each run from the same earlier save, then keep its saves separate.

| Scene | What to compare |
|---|---|
| Prologue, after the mirror | Descend the stairs after using the mirror. Watch for a crash or a blocked descent. [Steam report](https://steamcommunity.com/app/22340/discussions/0/360672383117882858/) |
| A Visit to Old Town, newspaper office | Unbolt the left exit. The right-hand room with the hanging body is a separate reported crash spot. [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Call_of_Cthulhu:_Dark_Corners_of_the_Earth) |
| Hogg’s office | Move the bookcase and check whether its animation completes and the route opens. [PCGamingWiki](https://www.pcgamingwiki.com/wiki/Call_of_Cthulhu:_Dark_Corners_of_the_Earth#Hogg.27s_Office_bookcase_crash) |
| Escape from Innsmouth, Gilman Hotel | Work the door bolts, move the shelf, and continue through the window. Compare door timing and furniture movement. The full escape has passed one higher-rate playthrough. [PC Gamer scene walkthrough](https://www.pcgamer.com/great-moments-in-pc-gaming-the-hotel-chase-in-call-of-cthulhu-dark-corners-of-the-earth/) |
| The Air-Filled Tunnels, final escape | Start from level entry or the preceding level with **Double Escape Time** off. Compare the doors, checkpoints, falling rocks, and time to escape. [Steam escape report](https://steamcommunity.com/app/22340/discussions/0/600787351825040778/) |

Record the edition, scene, frame-rate setting, measured FPS, and whether the same result occurs at 60 FPS. These are reported trouble spots or comparison scenes. Several causes still need to be isolated. [Tracking issue #53](https://github.com/coreydwillis/DCotE-Launcher/issues/53)

## The Launcher Is Gone After a GOG Galaxy Repair

**Verify / Repair** restores the original launcher and exe. Run `DCoTE_Launcher_<version>_Windows_Setup.exe` again and select **Update**.
Your settings are kept.

## The Setup Says the Game Version Is Unknown

The setup supports the GOG and Steam editions and the launcher is tested in-game with GOG 1.0(A). Setup also accepts builds that are compatible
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

## ReShade

- **An archive can't be unpacked.** Check that the download has finished. On Windows 10, the launcher may need
  [7-Zip](https://www.7-zip.org) for some archives. Install it, or unpack the archive yourself and use **Choose folder**.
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
**Settings > Crash reports**, and it's on by default.

For other problems in the game, turn on the log:

1. Open `Engine\scripts\CoCHD.ini` in a text editor.
2. Under `[Debug]`, set `Log=1`.
3. Start the game and reproduce the problem. The log is `Engine\scripts\CoCHD.log`.
4. Set `Log=0` again when you're done.

### On macOS and Linux

When the game stops, attach `game.log` and `convert.log` from this folder:

| System | Folder |
|---|---|
| macOS | `~/Library/Application Support/DCoTE Recomp` |
| Linux | `~/.local/share/dcote-recomp` |
| SteamOS and Bazzite (Flatpak) | `~/.var/app/io.github.coreydwillis.DCoTELauncher/data/dcote-recomp` |

In Finder, select **Go > Go to Folder** and enter the path.

Logs can contain folder names from your PC. Look through files before you share them.

## Report a Problem

[Open a bug report](https://github.com/coreydwillis/DCotE-Launcher/issues/new?template=bug_report.yml). For problems with
making mods, use [DCoTE Mod Studio's issues](https://github.com/coreydwillis/DCoTE-mods/issues). See
[Contributing](../CONTRIBUTING.md) for details.

## Related

- [Getting Started](getting-started.md)
- [Technical Notes](technical-notes.md)
