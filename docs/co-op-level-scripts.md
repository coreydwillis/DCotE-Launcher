# Co-op and the Level Scripts

> Why co-op games drift apart in a level, and the plan that keeps every level in step by sharing the game's own
> script commands. Written from a survey of every level script in the game (December 2026). Status as of
> Launcher 0.7.1, protocol 12.

The per-level detail, one page per script bundle with every script, change, event and object hook, is in DCoTE Mod
Studio's [Level scripts reference](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/level-scripts/README.md).
How a level's scripts start is explained in its
[Script logic and multiplayer](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/multiplayer-script-logic.md)
guide. How the shared world itself works is in [Multiplayer Design](multiplayer.md#the-shared-world).

## Why games drift apart

Every player's game runs its own copy of every level script. Whether a change happens in every game or only one
depends on what started the script:

| Started by | Runs in |
|---|---|
| The level's start: the top-level script in `scripts/<bundle>/` and everything it starts | Every game |
| An object in the level file: a trigger walked into, a use point used, a door opened, a pickup taken | Only the game of the player who did it |
| Another script (`RunScript`, `RunGameScript` and the rest), a timer (`D_SetScriptTimer`) or a character's start script (`AddCharacter`) | Wherever the script that started it runs |
| An event (`D_GenerateEvent`, `D_GenerateAiEvent`, `SendEvent`) answered by `SetEventResponse` or `SetEventResponseEx` | The game that raised the event |
| An event the game raises itself, such as `Action<Name>` when a player uses a character | The game where it happened |

Most story progress comes from objects, so most of it happens in one game only. Across all levels, 7,290 world
changes come from scripts that only one player's game runs (7,264 in the first count on #230, before 08 Boat's
level file was read). 302 events are raised only by such scripts, and 143
more come from the game itself.

The policeman on 01 House's top steps (#227) shows the whole chain. The trigger `PLANAR_TRIG_EXTERNAL_02` runs
`gamescripts/01_house/instruct_player.hfs` in the game of the player who walked into it. That script raises
`Instruct_Player`, and Police1's answer `scripts/01_house/police/police1/police1instructplayer.hfs` turns off the
barrier with `D_SetStaticPhysicsCollidable("SP_TOP_STEPS_01", 0, 0)`. Every step runs in one game, so the barrier
went away for one player only. `gamescripts/01_house/corner_cultist_run.hfs` later turns it back on, also in one game.

Fixing such events one at a time doesn't scale: 01 House alone has 723 of these changes. They all come from a short
list of script commands, so the plan shares the commands, not the events.

## The plan: three mechanisms

The parent issue is [#229](https://github.com/coreydwillis/DCotE-Launcher/issues/229).

### 1. World state (mostly done, #230)

74 script commands set the state of a named object, and the last call decides it: barriers
(`D_SetStaticPhysicsCollidable`), triggers (`D_EnablePlanarTrigger` and the other trigger kinds), use points
(`D_EnableActionNode`), doors, ladders (`D_SetLadderEnable`), culled geometry (`D_CullGeometry`, `D_TaggedGeomCull`),
scenery morphs, pickups and particles. The full list is the "World state" group of the Mod Studio
[command list](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/level-scripts/commands.md).

Since 0.6.12 (protocol 10) the hook catches these calls at the game's script dispatcher and shares them as
`MP_W_CMD` facts: the level, the game's function number and the object, with the call's values. The host keeps the
last value, and a player who joins late gets the whole table. 43 of the 74 functions are shared
today (`mpg_world_commands` in `src/multiplayer/mp_game.h`). Doors open, close and lock through their own door facts;
the other surveyed commands aren't shared yet, and the command list shows which they are. A trigger switched off is now off in every game,
so it can't fire a second time in another player's game.

### 2. Scripts played in every game (started, #231)

A script that a level object starts runs only in that player's game, and so do the answers to the events it raises,
its cutscenes and its character moves. The fix is to play the same script in every game with the player-only
commands muted.

Since 0.7.1 (protocol 12) scripts in `mpg_mirrored` are played in every game. Each game counts how many times a level
object started each listed script and shares the count as `MP_W_RAN`; a game with a lower count runs the script once
more. While such a script runs, the 124 player-only functions in `mpg_muted` do nothing: the camera, input, the
player's moves and locks, screen effects, damage and sanity, the "Player-only effects" group of the command list.
The list starts with four 01 House scripts: the guard's follow event, the shot at the bedroom window, and the
collapsing steps and beam under the house.

Still to do:

- **More scripts.** Each level page in the Mod Studio reference lists its object hooks and the scripts they start;
  those are the candidates for `mpg_mirrored`, level by level in story order.
- **A policy per script.** Each hook script needs one of: play in every game (the default), run on the host and share
  the results, keep to the player (hints, the player's speech, inventory views), or bring the other players to the
  player afterwards (doors that close behind one player, #189). The plan keeps this as a per-level data file that Mod
  Studio can edit ([DCoTE-mods #119](https://github.com/coreydwillis/DCoTE-mods/issues/119)).
- **Scripts started in turn.** Scripts a mirrored script starts aren't followed yet.
- **Events from the game.** `Action<Name>` and the other events the game raises need the same treatment: the game
  that raised one tells the others, and they raise it on that character.
- **Doors.** Once door opens are shared, a door's "opened" hook (DOOR event 7) can fire in the other games too, so
  the host should count each (object, event) once.
- **Cutscenes that take control** (`D_PlayDobCutScene` with `D_SetInputMode`) should play for the player who set them
  off, and only their world part for the others, or for everyone as a host setting.

### 3. Globals, progress and story items (partly done, #232)

Since 0.6.12 whole-number globals are shared: `SetGlobalInt`, array entries and the persistent form, which keeps a
value across levels. Globals whose names show they are one player's own (speech, sound and music handles, skip flags,
camera, input, sanity, hints) stay in that game (`mpg_global_mine`).

Still to do:

- **Float and point globals.** Mostly timers and positions, so each needs a look before it is shared.
- **Progress.** `nGamePart` in 05 Streets Three and 06 Refinery records how far the player got: triggers set it and
  the level start reads it back after a load. The 42 globals named `P02_` to `P10_` and `PERSIS_` carry the story
  to later levels. The host's value should win for all of them.
- **Journal entries.** Items and weapons a script hands out already reach every player: `AddToInventory` and
  `AddPlayerWeaponItem` are in `mpg_world_commands`, and 01 House's story items are given to everyone through
  `mpg_story_items`. Journal entries (`D_JournalAddEntry`) aren't shared yet. Health kits and ammunition stay with
  the player who took them.

## Characters

The level's start adds characters in every game, so they mostly match. What splits them is one-player scripts that
activate, deactivate, move, kill or add characters. In 01 House the trapdoor slam deactivates Police1 to 3 and
Cultist1 to 3 and adds Police5 in one game only. Playing those scripts in every game (mechanism 2) carries these over,
and deaths are already shared. Every `AddCharacter` in every level, with its model and start script, is listed on the
level pages, for the cross-level character work and for a host that owns the enemies' AI later.

## Order of work

1. Mostly done: world state, 43 of the 74 commands (#230, 0.6.12).
2. Done: whole-number globals (#232, 0.6.12).
3. Started: scripts played in every game, beginning with 01 House (#231, 0.7.1).
4. Next: float and point globals, progress and journal entries (#232).
5. Then: grow the mirrored list and its policies level by level, with two players in story order, starting with
   04 Jail Break, the first level with fights between positions.

## What the survey couldn't see

Object hooks were read from 12 of the game's 31 level files: 01 House, 02 Streets One PT1, 04 Jail Break, 05 Streets
Three and its PT1, 06 Refinery Explosion, 08 Boat and the cutscene levels. In the other levels the reference marks a
script that nothing names as "1P?", most likely an object hook. Mod Studio's `dcotemod level logic` reads every level
file from an installed game and fills that in.
