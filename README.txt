Dark Corners of the Earth Launcher
==================================================

A launcher and fix pack for Call of Cthulhu: Dark Corners of the Earth (GOG or Steam) on
Windows 10 and 11. It fixes the game's known problems, runs it at your monitor's resolution,
and adds controller and mod pack support. There are also versions for macOS and Linux.

Online guide: https://github.com/coreydwillis/DCotE-Launcher/tree/main/docs

Install
-------
  Run DCoTE_Launcher_<version>_Windows_Setup.exe. It looks for GOG and Steam installs, checks the game files and installs.
  Then start the game from "Dark Corners of the Earth Launcher" (desktop or Start
  menu), or from GOG Galaxy as usual. The fixes are active either way.
  DCotELauncher.exe is installed in Engine. GOG Galaxy's "Settings" entry opens it through
  the original launcher path. The original executable is backed up and restored on uninstall.

  Update: run the new version's setup and select Update. Your settings are kept.

  Uninstall: Windows Settings > Apps, the Start menu entry "Uninstall Dark Corners of the
  Earth Launcher", Settings > Uninstall in the launcher, or the setup. Every original
  file is restored. Saved games, key bindings and your mod packs are kept.

Using the launcher with a controller
  D-pad or stick selects and changes, A switches, LB and RB change the page, Y applies and
  Start plays.

Display
-------
  * Automatic uses your monitor's native resolution on every start, including from GOG Galaxy.
    Set a custom resolution in the launcher if needed.
  * The 3D camera uses the render aspect ratio. Menus, HUD and text on wide displays are
    centered in a 4:3 area. Based on research from CoCFix by cerwym (https://github.com/cerwym/CoCFix).
  * The Display page has a vertical field-of-view slider from 50% to 160%.
    Set it to 100% for the original field of view.
  * Display mode: fullscreen, borderless window or window, all safe with Alt+Tab. The
    launcher uses a windowed Direct3D device in all modes. Fullscreen may change the display
    refresh rate for the selected cap and restores the desktop rate on exit.
  * The default cap is 60 FPS. Select 30 FPS or a higher cap up to 240 FPS. VSync waits for
    the display refresh to reduce tearing. The frame-rate
    cap also applies with VSync off.

Graphics
--------
  * MSAA anti-aliasing and up to 16x anisotropic texture filtering.
  * A glow around lamps, which the PC version leaves out. Can be turned off.
  * Xbox lighting and brightness presets, and 4:3 framing for prerecorded videos.
  * ReShade, with qUINT or the Nostalgy preset: download them and choose the files on the
    ReShade page, which also has an on/off switch and the most useful settings.
  * The in-game brightness option and screen flashes work again. The game sets both with a
    gamma ramp, which Windows ignores in borderless fullscreen, so the launcher's fixes apply
    it to the picture themselves. Tip against the gray haze in fog: lower the brightness a
    little in the game's menu.
  * Film grain and scratches can be turned off (launcher > Graphics). On by default, as in
    the original.

Game
----
  * Bodies After Death sets how long bodies stay after combat or scripted deaths: 1, 5 or 15
    minutes, Never Fade (until the level unloads) or Game Original. The default is 5 minutes.
    A mod pack or Mod Studio project can set its own time, which replaces this setting.
  * Loading Screens keeps the hints up for 10 seconds by default. You can choose a different
    duration, keep the screen up until you press a button, or use the original game timing.
    Space, Enter or A continues. Right arrow or d-pad right shows the next hint.
  * Intro videos: play all, skip the recommended ones, skip all, or pick each one.
  * 24-hour time in save names, so the game can overwrite full save slots.

Cheats
------
  Optional gameplay cheats, unlocks and developer options. Apply the toggles, then
  restart the game. Start a new game once for the difficulty and cinematics unlocks.
  Unlocks can stay in your profile. If a mod replaces a level script archive, its
  version takes priority over cheats that change that archive.

Compatibility
-------------
  * Large Address Aware lets the 32-bit game use up to 4 GB for large textures and mods.
  * Single CPU core is an optional workaround for repeated crashes.

Mouse and keyboard
------------------
  Menu cursor size is set on this page.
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
  "Modern (WASD)" presets. New players start with Modern (WASD). Hold Del to clear a binding. They are saved in the game's own
  options (Documents\Bethesda\Call of Cthulhu\Options\Configuration.Data), which the game
  creates the first time it runs.

Controller
----------
  The PC version only knows keyboard and mouse. The launcher's fixes turn an Xbox controller
  or a PlayStation controller (DualShock 4 or DualSense, read directly over USB or Bluetooth,
  with no Steam or DS4Windows needed) into the keys of your key bindings, so changed bindings
  apply to the pad too.
  * Layout: left stick walk, right stick look, RT fire, LT aim, A action, B crouch, X reload,
    Y jump, right stick click sneak, View inventory, Start menu, LB quick heal, RB next weapon,
    d-pad up skip scene, d-pad down show or hide weapon, d-pad left and right lean.
    PlayStation: Cross = A, Circle = B, Square = X, Triangle = Y, L1/R1 = LB/RB,
    L2/R2 = LT/RT, Share/Create = View, Options = Start.
  * Walking speed follows the tilt, as on the Xbox: a light tilt sneaks, a full tilt walks.
  * Walk in any direction. Within 15 degrees of straight ahead you walk exactly straight.
  * Plug the pad in or out at any time. Mouse and keyboard keep working.
  * In menus the d-pad selects entries, the stick moves the pointer, A confirms and Start
    goes back. B only ever crouches.

Sound
-----
  The Sound page offers Speakers (default game mix), Headphones (stereo), and 5.1 Surround.
  Use 5.1 Surround only with physical surround speakers. On stereo speakers or headphones,
  loud effects such as gunshots may distort and dialogue may drop out, even if Windows reports
  surround support. Select Speakers (default) or Headphones (stereo) as appropriate, then
  restart the game.
  Set volume levels in the game's own menu.

Mods
----
  The launcher's Mods page lists the mod packs in mods\ModPacks. Ticked packs are applied
  when you select Play, and Import adds a pack someone shared as a .zip. Two packs come with
  the launcher and are off by default: Fast as Fuck and Snail Mail. Updates keep the packs
  already in your mods folder.
  To make your own mods, use DCoTE Mod Studio: https://github.com/coreydwillis/DCoTE-mods

Notes
-----
  * GOG Galaxy's "Verify / Repair" restores the original launcher and exe. Run the setup
    again and select Update.
  * Known bugs of the original remain: Hoggs' bookcase in chapter 3, and the newspaper
    office (avoid the room with the hanged man). Saves made above 60 fps can carry bugs.
  * Crash reports are in Engine\crashes. For a log, set Log=1 under [Debug] in
    Engine\scripts\CoCHD.ini. The log is Engine\scripts\CoCHD.log.

Versions
--------
  0.7.3  Multiplayer: Public Games is now a list with a Join button for each
         room, near the top of the page, and it updates by itself. Online Room
         (PsyNet) is on unless you turned it off or used Host or Join in
         0.7.2, so a game you host shows in Public Games with your player name.
         Turn off List Publicly to let in only players with the room code.
         New players are called Player until they type a name.
  0.7.2  Multiplayer: play online without opening a port (#244). Turn on
         Online Room (PsyNet) and Host: the launcher shows a room code, such
         as HOUSE-571, and friends type it in Join, or pick the room under
         Public Games. The game's traffic goes through the PsyNet server
         (psynet-server 2.0, shared with Psychonauts), encrypted. Join by
         address works as before. Protocol 12: 0.7.1 players can still join
         by address; room codes need 0.7.2 on every computer.
  0.7.1  Multiplayer: some level scripts that one player sets off now play in
         every player's game (#231). In 01 House the steps that collapse and
         the beam that falls under the house, the cultist shot at the bedroom
         window and the policeman who follows you happen for everyone. In the
         other players' games these scripts leave their own player alone: no
         camera moves, screen effects, locked controls or damage. Protocol 12:
         every player needs 0.7.1.
  0.7.0  Multiplayer: added a host Allow Mods toggle on Windows, macOS and
         Linux. When off, applied mod packs are temporarily turned off for the
         host and every joining player while in multiplayer (preserving each
         player's saved mod list), and modded clients are refused at the
         protocol level. Raised the player limit to 8 and added Mode and Map
         selection for Deathmatch, Team Deathmatch, Elimination, Relic Hunt,
         Relic Keeper, Zones, Contagion, Hunted, Tribute, Bloodthirst, Raid,
         Last Stand (Horde) and Escape from Innsmouth (#162, #211). Added
         jumping and death movement flags to prevent mid-air floor teleports
         (#186). Fixed 01 House co-op issues: the top-steps barrier stays open
         for all players after talking to the officer, other players stay
         visible underground after the stairs collapse via direct off-navmesh
         placement, the MoveAI off-mesh crash near the autopsy/crystal room is
         fixed on all platforms, sound handles are kept local and the Yithian
         crystal is shared. Renamed the Windows install folders from _HDPatch
         to _DCoTELauncher with automatic migration, and added full AppStream
         and Flathub/Bazaar metadata for the Flatpak. Protocol 11: every player
         needs 0.7.0.
  0.6.13 Multiplayer: fixed the host check before Join on Windows, macOS and
         Linux to send protocol 10 instead of 9, so players on the latest
         version can connect to each other across every system (#235).
  0.6.12 Multiplayer: the host can turn on Twice the Enemies: each enemy a
         level adds comes twice in every player's game, beside the first one,
         and its death is shared like any other (#203). A character whose
         ground falls away, like the cultist when the stairs collapse, is taken
         out of every game instead of crashing the other player (#226). When
         one player talks to the cop, the barrier he clears opens for everyone
         (#227). What the level scripts change in the world, like barriers,
         triggers and doors, and the story globals they set, like who is dead
         and what has been done, now reach every player (#230, #232).
         Protocol 10: every player needs 0.6.12.
  0.6.11 Multiplayer: when one player set off a cutscene that walked them away, as
         upstairs in 01 House, the other player's game crashed. Making another
         player's character again now waits until the game has let go of the
         old one, and gives the new one a model and a name of its own; and it
         happens only after three teleports in a row didn't hold (#219).
         Windows: the launcher comes back whole after the game closes, not
         minimized and half drawn (#220). Linux: the multiplayer lines are drawn
         in the game, as on Windows and macOS, not in the window title (#207).
         01 House's late events happen for everyone: the yard gun battle and
         its slow motion, the autopsy button, the Yithian door, the crystal
         and the gate (#200). The host picks the difficulty on the
         Multiplayer page, and every player plays at it (#202). The host can
         turn on friendly fire: a shot at another player's character hurts
         that player in their own game, and the character never disappears;
         off, shooting another player does nothing (#204). Protocol 9: every
         player needs 0.6.11.
  0.6.10 Multiplayer: the end of 01 House no longer shares its freed doors and
         pickups or crashes the next level: the game keeps the player while it
         loads the next level, and that is now noticed. After the stairs under
         the hatch fall, another player's character that the game keeps putting
         back upstairs is made again where that player is. When one player
         goes on to the next level, the others follow 15 seconds later.
         Protocol 8: every player needs 0.6.10. Windows: if the fixes don't
         run, the launcher starts the game again from Explorer, as a
         double-click does; the setup always opens the launcher that way; a
         compatibility mode the launcher was started with is no longer passed
         on to the game; Engine\launcher-start.log says where dinput8.dll and
         d3dx9_28.dll came from and how Windows picked them; and the launcher
         says when the game ended because of an error, as on macOS and Linux.
  0.6.9  Windows: Play, Host and Join now start the game the same way, so Host and
         Join no longer start the original game after a launcher update. The
         launcher checks that its fixes really run, starts the game again once if
         they don't, and writes what it found to Engine\launcher-start.log. The
         launcher now stays open, minimized, while you play, as on macOS and Linux.
  0.6.8  Multiplayer no longer crashes the game when a level ends and the next one
         loads: the game no longer makes the other player's character there with
         01 House's setup. Players don't see each other after 01 House yet. Still
         protocol 7.
  0.6.7  On Windows, the first start of the game after a launcher update could run
         without the launcher's fixes and without multiplayer. The launcher now notices
         and starts the game again by itself. In multiplayer, the game says
         when a player joins or leaves, and when the host stops answering. Still
         protocol 7.
  0.6.6  On Windows, the host's game says on the main menu that it waits for another player,
         and a joining player's game says that it's joining, until the level starts. Still
         protocol 7, so 0.6.5 and 0.6.6 play together.
  0.6.5  Multiplayer shares pickups: one that a player takes is gone in every game,
         and that player has it. Another player's character stops walking in place
         while that player stands. All players need protocol 7, so 0.6.5 on every
         computer.
  0.6.4  Any player, the host too, can use Teleport to Player on the Multiplayer page or
         press F10 to go to another player, such as past a door that closed behind
         them. With more players, each use goes to the next one. A player who loses
         the host for a few seconds and joins again keeps sharing doors, deaths and
         keys. Players still need protocol 6, so 0.6.3 test builds can play along.
  0.6.3  Multiplayer shares door locks and selected 01 House story items. Guests
         can catch up with F10 or the launcher button, and the first door and
         hatch bring stragglers through. All players need protocol 6.
  0.6.2  Multiplayer shares doors and characters who die. The host waits at the main
         menu until another player joins, so both start together. Other players move
         evenly over Wi-Fi. A crash in the hatch scene of 01 House is fixed. Players
         need 0.6.2 on every computer.
  0.6.1  Multiplayer shares where each player looks: another player's character turns
         there when standing. The host shows as Jack. Loading screens aren't held in
         multiplayer. Players need 0.6.1 on every computer.
  0.6.0  Multiplayer checks the host before Join and says why it can't connect, instead of
         starting the game alone. The game waits for the host, and every start writes
         multiplayer.log. macOS asks for the Local Network permission it needs.
  0.5.9  Multiplayer fixes: Host and Join now start 01 House on Windows, a player who
         joins no longer crashes the host, and the game goes on when its window isn't in
         front. Multiplayer (Preview) is its own page in every launcher.
  0.5.8  A new multiplayer preview in every launcher: up to 4 players on Windows, macOS
         and Linux, together. Host or join from the launcher, with your own settings,
         fixes and mods; the game goes straight to 01 House, and other players walk
         and run as characters of the game.
  0.5.7  More than 8 characters that attack you at once no longer crash the game.
         A preview of two-player movement in 01 House over a local network.
  0.5.6  Characters that a mod turns on you no longer crash the game in levels without
         combat positions, such as the first streets of Innsmouth.
  0.5.5  Mods that shorten the game's settings no longer crash it at start.
         Limits for mod pack zips from other people. A damaged mod
         pack no longer stops the Linux launcher.
  0.5.4  Linux: a fix for the game's blank window on Wayland, and fewer Flatpak permissions.
         Mod packs use dcotemod 0.7.1.
         The setup's file name has the version and the system, as the other downloads do.
  0.5.3  One release for Windows, macOS, and Linux. Mod packs use dcotemod 0.7.0.
  0.5.2  Fast as Fuck multiplies the two jump speeds by 2 instead of 5. Removed the cheat that
         hid cutscene overlays. Film grain and 4:3 videos are on the Graphics page.
  0.5.1  Fast as Fuck sets seven player movement speeds to 5x. Snail Mail halves movement
         speeds for 20 enemy profiles. Mods shows overlapping settings and which pack wins.
  0.5.0  Loading cards show their pictures and tips from the first card. New installs default
         to 10-second loading screens. Added a 30 FPS cap, red and custom subtitle colors,
         and a preview of loose files that overlap between enabled mod packs.
  0.4.23 Experimental frame-rate caps up to 240 FPS, fixes for long-running game clocks
         and loose-object push damping, and updated fullscreen and VSync labels.
  0.4.22 Loading Screens on the Game page keeps the hints up long enough to read. Fixed a crash at
         start with shortened mod settings, and one when a script changes a missing character.
         Blue and red lamps glow in their color. Subtitles can be as small as 50%, and their
         preview is closer to the game's size. The setup recognizes the Steam version.
  0.4.21 New Accessibility page: subtitle color, size and background, and the
         strength of screen shake, white flashes, view distortion and control drift.
  0.4.20 Window mode can be moved and fits the screen. Options changed in the game and settings
         edited in CoCHD.ini are kept. Invert mouse no longer affects the controller. Importing
         the Czech dub shows its progress, and uninstalling removes it.
  0.4.19 Lamps glow. Czech dub support and Czech launcher. New default controller buttons, with
         the inventory on View.
  0.4.18 New Settings page with language, updates, crash reports, reset and uninstall.
  0.4.17 Switches slide, as in Windows 11.
  0.4.16 The launcher and setup are also in Spanish, French and Japanese.
  0.4.15 Moves the volume note on the Sound page to the audio profile.
  0.4.14 A simpler About page.
  0.4.13 Spells out the name of the KISS switch.
  0.4.12 The KISS switch at the top right shows only the core settings. Off by default.
  0.4.11 Controller buttons follow changed key bindings. Subtitles can be turned off in
         the launcher, and the switch shows what the game is set to. "Reset all settings" on
         the Compatibility page returns every page to its defaults. New players
         start with the Modern (WASD) keys. Saved key bindings don't change.
         Adds your downloads of Sharp Corners of the Earth (Graphics) and ReShade (new page),
         with switches for both.
         Messages and questions match the launcher's design.
  0.4.10 Guards one cause of crashes when skipping an in-game cutscene. The About page links
         to every credited project.
  0.4.9  Bodies After Death for combat and scripted deaths. All Weapons supports
         verified level bundles rebuilt by Mod Studio.
  0.4.5  Stereo headphone profile and 5.1 compatibility guidance.
  0.4.4  Keep gameplay FOV through camera rebuilds and extend its range to 50-160%.
  0.4.3  Vertical field-of-view slider with 1% steps and a live percentage.
  0.4.2  Optional Cheats tab for gameplay, unlocks and developer options.
  0.4.1  Game-driven XInput rumble, optional analog lean, separate character lighting,
         skippable legal video, relocated save notices, and local crash reports.
  0.4.0  Native 4K, optional Xbox lighting and brightness, shader packs, and 5.1 audio.
         New Display, Graphics and Compatibility tabs. Windows binaries are now
         DCotELauncher.exe and DCotELauncher_Setup.exe.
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
  * Engine\dinput8.dll: Ultimate ASI Loader 7.7.0 by ThirteenAG, loads Engine\scripts\*.asi
  * Engine\scripts\CoCHD.asi/.ini: the launcher's fixes (resolution, fullscreen, frame rate,
    gamma, film grain, mouse, controller, mods folder). How they work:
    https://github.com/coreydwillis/DCotE-Launcher/blob/main/docs/technical-notes.md
  * Engine\CoCMainWin32.exe: Large Address Aware bit (optional; original in _DCoTELauncher_Backup)
  * Engine\DCotELauncher.exe: the launcher
  * Engine\CoCDCoTELauncher.exe: GOG Settings forwarder (original in _DCoTELauncher_Backup)
  * Development\pcvideo: logo videos moved to _DCoTELauncher_Backup\pcvideo when skipped
  * _DCoTELauncher\DCoTE-mods\dcotemod.exe: applies mod packs that rebuild level scripts
  * Registry (HKCU\Software\Bethesda Softworks\Call Of Cthulhu DCoTE\Settings):
    the game's own display, subtitle and language settings

Credits and license
-------------------
  Maintained by Corey Willis (https://github.com/coreydwillis). Copyright 2026 Corey Willis for his launcher contributions.
  Based on the CoC DCotE HD Patch by BockwurstWilly:
  https://github.com/BockwurstWilly/CoC-DCotE-HD-Patch
  Builds on work by:
    cerwym        https://github.com/cerwym
    ThirteenAG    https://github.com/ThirteenAG
    sucklead      https://github.com/sucklead
    PCGamingWiki  https://www.pcgamingwiki.com/wiki/Call_of_Cthulhu:_Dark_Corners_of_the_Earth
  Use, modify and share for noncommercial purposes under PolyForm Noncommercial 1.0.0.
  See Licenses\License.txt for the short notice and Licenses\PolyForm-Noncommercial-1.0.0.txt
  for the full terms. See CREDITS.md and THIRD-PARTY.txt for other contributors and licenses.

Call of Cthulhu: Dark Corners of the Earth (c) 2005 Bethesda Softworks LLC. This is an
unofficial fan project and contains no game files.
