Dark Corners of the Earth Launcher 0.3.12
==================================================

A launcher and fix pack for Call of Cthulhu: Dark Corners of the Earth (GOG release) on
Windows 10 and 11. It fixes the game's known problems, runs it at your monitor's resolution,
and adds controller and mod pack support.

Online guide: https://github.com/coreydwillis/DCotE-Launcher/tree/main/docs

Install
-------
  Run CoCHD_Setup.exe. It finds the game through GOG, checks the game files and installs.
  Then start the game from "Dark Corners of the Earth Launcher" (desktop or Start
  menu), or from GOG Galaxy as usual. The fixes are active either way.
  The launcher replaces the original launcher (CoCDCoTELauncher.exe, which is backed up), so
  GOG Galaxy's "Settings" entry opens it too.

  Update: run the new version's setup and select Update. Your settings are kept.

  Uninstall: Windows Settings > Apps, the Start menu entry "Uninstall Dark Corners of the
  Earth Launcher", About > Uninstall in the launcher, or the setup. Every original
  file is restored. Saved games and settings are kept.

Using the launcher with a controller
  D-pad or stick selects and changes, A switches, LB and RB change the page, Y applies and
  Start plays.

Graphics
--------
  * Resolution taken from the monitor on every start, also from GOG Galaxy. The game's
    interface can't go wider than 3264 pixels, so wider monitors render at 3264 pixels wide
    with the monitor's aspect ratio (4K: 3264 x 1836) and are scaled up. A custom resolution
    can be set in the launcher.
  * ThirteenAG's Widescreen Fix: correct aspect ratio, HUD, text and videos.
  * Display mode: fullscreen, borderless window or window, all safe with Alt+Tab. The
    original crashes on Alt+Tab in fullscreen, because it resets the graphics device without
    releasing its resources. "Fullscreen" is therefore a borderless window over the whole
    monitor, and the monitor runs at 60 Hz while you play (back to the desktop rate on exit).
  * Frame rate locked to 60 fps. Above that, the game is unstable: crashes, hanging scripts,
    and the known stairs and bookcase bugs. VSync at 60 Hz in fullscreen, otherwise a precise
    frame limiter.
  * Anti-aliasing (MSAA, an original feature) and 16x anisotropic texture filtering.
  * The in-game brightness option and screen flashes work again. The game sets both with a
    gamma ramp, which Windows ignores in borderless fullscreen, so the launcher's fixes apply
    it to the picture themselves. Tip against the grey haze in fog: lower the brightness a
    little in the game's menu.
  * Film grain and scratches can be turned off (launcher > Graphics). On by default, as in
    the original.
  * Large Address Aware: the 32-bit game may use 4 GB of memory instead of 2 GB (for HD
    texture mods).

Mouse and keyboard
------------------
  The original turns the view 0.35 degrees per mouse count at the middle of its slider,
  which was made for 400 DPI mice: with today's mice even the slowest setting is far too
  fast. It also multiplies mouse movement by the frame time, so the same hand movement turns
  further when the frame rate drops.
  "Modern mouse control" (in memory; the exe stays unchanged):
  * The same turn at any frame rate.
  * Sensitivity on the Counter-Strike scale (0.022 degrees x value per count). If you know
    your value from other shooters, use the same one. No DPI needed; the in-game slider is
    then ignored.
  * No smoothing, no acceleration, no rounding.
  Measured in the game: with sensitivity 2.0, 1000 counts turn exactly 44.00 degrees at both
  60 and 30 fps.
  Key bindings and invert mouse can be set in the launcher, with "Original" and
  "Modern (WASD)" presets. Hold Del to clear a binding. They are saved in the game's own
  options (Documents\Bethesda\Call of Cthulhu\Options\Configuration.Data), which the game
  creates the first time it runs.

Controller
----------
  The PC version only knows keyboard and mouse. The launcher's fixes turn an Xbox controller
  or a PlayStation controller (DualShock 4 or DualSense, read directly over USB or Bluetooth,
  with no Steam or DS4Windows needed) into the keys of your key bindings, so changed bindings
  apply to the pad too.
  * Layout as in the Xbox version's manual: left stick walk, right stick look, RT fire,
    LT aim, A action, X jump, B crouch, Y reload, right stick click sneak, View skip scene,
    Start menu, LB quick heal, RB inventory, d-pad up next weapon, d-pad down show or hide
    weapon, d-pad left and right lean.
    PlayStation: Cross = A, Circle = B, Square = X, Triangle = Y, L1/R1 = LB/RB,
    L2/R2 = LT/RT, Share/Create = View, Options = Start.
  * Walking speed follows the tilt, as on the Xbox: a light tilt sneaks, a full tilt walks.
  * Walk in any direction. Within 15 degrees of straight ahead you walk exactly straight.
  * Plug the pad in or out at any time. Mouse and keyboard keep working.
  * In menus the d-pad selects entries, the stick moves the pointer, A confirms and Start
    goes back. B only ever crouches.

Sound
-----
  The game mixes its sound only in software with FMOD Ex and follows the Windows speaker
  setup. The PC version has no EAX and no hardware 3D, so nothing is added. Best setup: set
  your real speaker layout in Windows (stereo, 5.1 or 7.1; headphones: stereo), subtitles
  and language in the launcher, and volume levels in the game.

Mods
----
  The launcher's Mods page lists the mod packs in mods\ModPacks. Ticked packs are applied
  when you select Play, and Import adds a pack someone shared as a .zip. Five packs come with
  the launcher.
  To make your own mods, use DCoTE Mod Studio: https://github.com/coreydwillis/DCoTE-mods

Notes
-----
  * GOG Galaxy's "Verify / Repair" restores the original launcher and exe. Run the setup
    again and select Update.
  * Known bugs of the original remain: Hoggs' bookcase in chapter 3, and the newspaper
    office (avoid the room with the hanged man). Saves made above 60 fps can carry bugs.
  * Diagnostics: set Log=1 under [Debug] in Engine\scripts\CoCHD.ini to get CoCHD.log.

Versions
--------
  0.3.12 Mod packs: files that are links are left out, and paths with a part ending in a
         dot or a space are refused, as are more program file types. Bundles dcotemod
         0.5.0 from DCoTE Mod Studio.
  0.3.11 About page: optional update check. On start the launcher asks GitHub for a newer
         release at most once a day and offers to open its page; Check now asks at once.
         Nothing is downloaded. Turn it off with Check for updates on start.
  0.3.10 Intro videos on the Game page: Play all, Skip recommended, Skip all, or Custom to
         pick each video. New installs skip the copyright notice and the Bethesda logo, and
         keep the Headfirst logo, the warning and the Call of Cthulhu intro.
  0.3.9  A silent update (/install /silent) keeps Large Address Aware and Skip intros as
         set in the launcher. The launcher can't crash anymore when it's closed while it reads
         the game's lines in the background.
  0.3.8  Follows 1.4.1. Version numbers start again below 1.0, the same as DCoTE Mod
         Studio's, because the launcher is still early and not ready for a full release.
         Renamed to Dark Corners of the Earth Launcher, with a new icon. No game artwork in the
         header. Large Address Aware moved from the setup to the Game page. Custom resolution
         has its own check box. Key bindings show again when the game saved them at a
         different place in its options file. The navigation shows a line from the game.
  1.4.1  Mods: script bundles larger than the game's own load whole. Crash reports list the
         registers and the game's return addresses.
  1.4.0  Renamed to Dark Corners of the Earth Complete Launcher. New look for the launcher
         and setup that follows Windows light and dark mode, high contrast and the accent
         color, with Windows 11 and Windows 10 styles. English-only guide and new online
         documentation.
  1.3.4  Mod packs: paths outside the pack and programs are refused. Bundles dcotemod 0.3.0.
  1.3.3  Inventory fixed above 2808 pixels wide (the health pulse and damage model were
         missing). Resolution now up to 3264 pixels wide (4K: 3264 x 1836).
  1.3.2  Save names use a 24-hour time, so full save slots are overwritten with a 12-hour
         (AM/PM) Windows time format too (switchable in the launcher).
  1.3.1  Resolution capped at 2808 pixels wide (3276 broke the inventory), wider monitors at
         2808 pixels (4K: 2808 x 1580), custom resolution in the launcher.
  1.3    New launcher look, launcher usable with a controller, on/off switches.
  1.2.2  Launcher and setup without a third-party logo.
  1.2.1  License now PolyForm Noncommercial 1.0.0 (non-commercial, credit required).
  1.2    Controller: analog walking speed and direction; PlayStation pads read directly;
         film grain switch; in-game brightness and screen flashes work again; clear a key
         binding (hold Del); launcher in English or German; d-pad menu navigation; pad
         layout as in the Xbox version.
  1.1    Key bindings in the launcher, controller support.
  1.0    First release.

Technical details
-----------------
  * Engine\dinput8.dll: Ultimate ASI Loader 7.7.0 (ThirteenAG), loads Engine\scripts\*.asi
  * Engine\scripts\CallOfCthulhu.WidescreenFix.asi/.ini: ThirteenAG, release 2024-09-11
  * Engine\scripts\CoCHD.asi/.ini: the launcher's fixes (resolution, fullscreen, frame rate,
    gamma, film grain, mouse, controller, mods folder). How they work:
    https://github.com/coreydwillis/DCotE-Launcher/blob/main/docs/technical-notes.md
  * Engine\CoCMainWin32.exe: Large Address Aware bit (optional; original in _HDPatch_Backup)
  * Engine\CoCDCoTELauncher.exe: the launcher (original in _HDPatch_Backup)
  * Development\pcvideo: logo videos moved to _HDPatch_Backup\pcvideo when skipped
  * _HDPatch\DCoTE-mods\dcotemod.exe: applies mod packs that rebuild level scripts
  * Registry (HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings):
    MultisampleMode, ActivateSubtitles, Language, ScreenWidth and ScreenHeight, the same
    values the original launcher writes

Credits and license
-------------------
  Based on the CoC DCotE HD Patch by BockwurstWilly:
  https://github.com/BockwurstWilly/CoC-DCotE-HD-Patch
  Copyright 2026 BockwurstWilly (https://github.com/BockwurstWilly) and Corey Willis.
  Licensed under the PolyForm Noncommercial License 1.0.0 (Licenses\License.txt).
  Bundled third-party files keep their own licenses (THIRD-PARTY.txt).

Call of Cthulhu: Dark Corners of the Earth (c) 2005 Bethesda Softworks LLC. This is an
unofficial fan project and contains no game files.
