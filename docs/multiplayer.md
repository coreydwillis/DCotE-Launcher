# Multiplayer design for DCoTE

This is the design for private cross-platform multiplayer in Call of Cthulhu: Dark Corners of the Earth. Build toward a varied roster of competitive modes and two-player co-op on the stock maps. The first milestone is two independently controlled actors on one map across separate computers. [Tracking issue](https://github.com/coreydwillis/DCotE-Launcher/issues/162)

## The Preview

A first test of playing together, in every launcher: Windows, macOS and Linux players can join each other.

1. Open the launcher and go to the **Multiplayer (Preview)** page in the sidebar. It is the same page on Windows, macOS and Linux.
2. One player clicks **Host**. The launcher shows that computer's address.
3. The others type that address and click **Join**. The launcher first checks that the host answers, and only then starts the game. If the host doesn't answer, it says so and why that can be, without starting the game.

Each game starts the way **Play** does, with the player's own settings, fixes, key bindings and mods. It skips the intro videos and goes into 01 House by itself: don't choose anything in the menu. The host's game waits at the main menu until another player joins, and then both start the level, so its cutscenes and scripts begin together. Players who join later go straight in. The host shows as Jack, and the players who join as police officers. They walk and run where those players are, and when they stand they turn to where those players look. Each state is shown at the time it was sent, from the last 16 that came, so a network that delivers them in bursts, such as Wi-Fi, doesn't make the characters jump. A player who stands isn't moved on, and a difference under 60 units or 2 degrees doesn't move or turn the character. Loading screens end as soon as the level is ready, without holding the hints for the Loading Screen Time setting.

| Need | Detail |
|---|---|
| Players | Up to 4 |
| Network | UDP port 39741 open on the host. On the internet, forward that port to the host, or use a VPN such as Tailscale |
| Game | GOG 1.0(A), or Steam's copy of it. Every player needs the same build |
| Saves | The game saves as usual, in the player's own save folder |

Known limits:

- Movement, where each player looks, characters who die, doors that open, close or lock, story keys and pickups that someone takes are shared (see The Shared World). Triggers and the rest of the story run on each computer on its own.
- Another player's character turns to where that player looks, but its head doesn't look up or down.
- Other players only show in 01 House, which has a character script that is safe for them.
- The game goes on when its window isn't in front, so the others don't lose that player. The pause menu doesn't open by itself then: press Escape for it.
- Everyone starts on the same spot, so at first the others stand where you stand.
- Cutscenes and level scripts run on each computer. They start together, but a cutscene one player skips still plays for the others.
- In a session the level's animation pools (`StaticPools`) get 40 more places. 01 House's 96 ran out in the hatch scene with another player's character in the level, and the game crashed.
- On Windows, Play, Host and Join start the game the same way, through the Windows shell (since 0.6.9; before, Host and Join started it directly and could get the original game after an update, #184). If the game opens its window and `CoCHD.asi` isn't running in it, the launcher closes it and starts it once more, from Explorer as a double-click does (since 0.6.10), and says so if the fixes still don't run.
- Every start on Windows writes `Engine\launcher-start.log`: who started the launcher and with what rights, the hook's files, Windows' copies of game files (VirtualStore), compatibility settings, whether the fixes ran, the DLLs the game loaded and whether it read the session.
- The first time a computer hosts, Windows asks to let the game through its firewall and macOS asks to allow incoming connections. Allow it, or nobody can join.
- On macOS 15 and later, the first Join asks to let the launcher find devices on the local network. Click **Allow**, then **Join** again. A new launcher version can ask again, because the app isn't signed by Apple.

### When It Doesn't Connect

| What you see | What to check |
|---|---|
| No answer from a host | The host clicked **Host** and its game is running; the address is the one the host's launcher shows; everyone has the same launcher version; the host's firewall lets the game use UDP port 39741 |
| macOS doesn't let the launcher reach the host | System Settings > Privacy & Security > Local Network: turn on Dark Corners of the Earth Launcher |
| Another version of the launcher | Every player updates to the same version |
| The game closes with a multiplayer message | The host stopped answering before the game was in 01 House. Start again from the Multiplayer page |

Every start with Host or Join writes `multiplayer.log` next to the game's `CoCMainWin32.exe` (on macOS and Linux, in the game's `Engine` folder): what was sent, what came back, and why a start failed. Please attach it to a report.

### How It Works

| Part | Where |
|---|---|
| The network and game logic, the same file on every system | [`src/multiplayer`](../src/multiplayer) here, `CoC-Recomp/mp_net.h` and `mp_game.h` in DCotE Recomp. `tests/shared_sources_test.ps1` checks they match |
| Tests with real sockets on Windows, macOS and Linux | [`tests/multiplayer_test.c`](../tests/multiplayer_test.c), run by the Multiplayer workflow |
| Windows game | [`src/asi/multiplayer.h`](../src/asi/multiplayer.h) in CoCHD.asi |
| macOS and Linux game | `CoC-Recomp/multiplayer.c` in DCotE Recomp |
| Launchers | `src/launcher/MultiplayerPage.cs`, `platforms/linux/.../window.py`, `platforms/macos/.../MainView.swift` |

1. The launcher writes `Engine/multiplayer-session.txt`: host or join, the address, the name and the level. Then it starts the game. The game reads the file and deletes it, so the next start is a normal game. A file older than 10 minutes is left alone.
2. Once the main menu has been on the screen for a second, the game starts the level. A host waits there first until another player has joined (`mp_players` of 2 or more), so everyone starts the level's scripts and cutscenes together; players who join later start at once. The frame code reads the menu on the screen from the menu manager (`0x6C8590`, which is `0x6C8560` + `0x30`) and starts the level by name with `0x40EA10` on the menu manager from `0x40FED0`, as the game's own level select does (menu action 2). No hook in the menu code is needed. (`0x40EB30` is Load Game: its second value is a save slot.)
3. Every frame, the player's position and view go to the others 20 times a second. The view is the camera's forward axis (`0x53E030` on the camera from `0x540EC0`), sent as a facing (`atan2(x, y)`, in radians, as the game keeps a character's facing) and a pitch. The host gives each player a slot and passes every state on to the others, so players only need to reach the host. A player silent for 5 seconds is gone; if it comes back, the host tells it to join again. A player of another protocol version is refused, and is told why. Datagrams of the wrong size, version or session, or with numbers that aren't finite, are dropped, and at most 256 are read a frame.
4. Another player is a character made the way a level script makes one: `CreateModel` (`0x5C9BF0`), `AddCharacter` (`0x5C9B20`) and `ActivateCharacter` (`0x5C9960`), with 01 House's `Stage1Hybrids.hfs` as its startup script. It's moved with the call behind `MoveToPositionWithoutSuspend` (`0x5BD970` on the character's mover), so the game animates it. It gets a new order when its player has gone 120 units from the last one, aimed 0.6 seconds ahead, and runs when it is more than 120 units behind. It's teleported (`0x5BD5F0`) when it falls 600 units behind, is 400 units higher or lower (another floor), or stays in one place for 3 seconds while the player is more than 150 units away. Each teleport is checked 0.3 seconds later: if the game put the character back near where it was (as it does after the stairs under 01 House's hatch fall, #199), the next try waits 2 seconds, and after three in a row the character is taken out and made again where its player is, at most every 10 seconds and 4 times in a level. The new one waits at least 2 seconds, until the old one is off the game's list (10 seconds at most), and gets a model and a name of its own: the old character's model goes with it, and a character made on it in the same frame crashed the game a moment later in the character update (`0x4A6FD4`, #219). If the level's models are cleared (the count at `0x8AAE08` goes down), the model is made again; a level with 50 models already gets none. Each player keeps the last 16 states it got from every other player (`MpPeer` in `mp_net.h`). A state is shown at the time it was sent, 100 ms in the past on the sender's clock, between the two states around that time; the difference between the clocks is the smallest delay seen in the last 2 seconds. So states that arrive in bursts still move the character evenly. Past the newest state it goes on for at most 200 ms, and only while that player moves at 5 units a second or more. A player who moved less than 2 units in 150 ms sends a speed of 0, and while its player stands, a character within 60 units gets no new order. While its player moves slower than 60 units a second, it's told to turn to where that player looks: the facing to turn to is at `+0x40` and `+0x44` of its actor (`[[character+0x168]]`), and the game turns its facing at `+0x48` towards it, as it turns its own characters. A facing written straight to `+0x48` is turned back. The host's character is Jack's model in 01 House (type 50, variant 1); the others are police (type 18).
5. The game writes `Engine/multiplayer-status.txt` about once a second: waiting, starting, playing, refused or failed, and the players.
6. A joining game waits at the main menu until the host has let it in, then starts the level. With no answer in 30 seconds, or a refusal, it writes `state=failed` with the reason, shows it in a message and closes, so nobody plays alone thinking they joined. If the host stops answering later, the player plays on and keeps asking to join again.
7. Before Join, the launcher sends a PING (`MSG_PING`, an empty body with session 0) to the host's port for up to 3 seconds. The host answers with a PONG: its player count and level. A PING joins nobody. A PING of another protocol version is answered with the version refusal, so the launcher can say why.
8. In a session the game runs without the focus. Its window procedure (`0x406910`) would pause the game on WM_ACTIVATEAPP and clear the active flag at `0x6C8074`, after which it stops drawing frames; the Windows hook and DCotE Recomp (a patch at `0x40694E`) pass that message on as "active". If the flag is clear anyway (a game started behind another window), the frame code sends WM_ACTIVATEAPP itself, with the window at `0x6C8044`.
9. Positions are only used once the game has placed the player: in a level's first frames a character is at 0 0 0, and a character put there crashes the game. Distances for following are on the ground (x and y), since a character's position is about 130 units above the player's.
10. In a session, the loading screen isn't held for the Loading Screen Time setting, and the game's own shortest time for a hint is cleared, so the level starts as soon as it is loaded.
11. A level's static pools are sized by `0x4CF2C0` from the level's `StaticPools` node, through `0x565BC0` (count, lasting) on each pool. In a session, a level pool with places gets 40 more (`mpg_pool_size`). Without it, 01 House's 96 `HfSkeletonAnimPlayer` places ran out in the hatch scene with another player's character in the level, and the game's error text overran its buffer and crashed it.
12. The Windows launcher waits up to 30 seconds after Host or Join for the game to read and delete `multiplayer-session.txt`. If it hasn't, it adds that to `Engine\launcher-start.log`, deletes the session and tells the player to start again. CoCHD.asi (0.6.9 and later) makes the events `Local\CoCHD.loaded.<pid>` and `Local\CoCHD.started.<pid>`, which the launcher checks after the game's window opens (`CheckHook`). See #184.

### The Shared World

Players should be in the same world: an enemy killed in one game is dead in every game, and a door opened in one is open in every one. Each game still runs the level's scripts itself. What must match is kept as a table of facts, each a type, a key and a value:

| Type | Key | Value | Seen here | Made to happen here |
|---|---|---|---|---|
| Dead | `01_HOUSE/Police2`: the level and the name `AddCharacter` gave | 1 | Byte 0 of the character's `CoCCharacterDeath` (`character+0x1A0`) is set | `CoCCharacterDeath` (`0x59B240`), as the script function `Kill` (`0x5B8620`) does. A death is never undone |
| Door | `01_HOUSE/HOUSE_BACKDOOR_01`: the level and the door's object name | 1 open, 0 closed | The door's `+0xA4`: 0 closed, 1 open, other values on its way | The door's `+0x50` (open) or `+0x54` (close), as `SetDoorOpen` (`0x5F5D30`) does, with no script to wake |
| Int | `01_HOUSE/Gun_Battle_Started`: the level and a level script's global (`D_SetGlobalInt`) | A one-time event: the slot + 1 of the player it happened to. A switch: the global's value | The global, read with `0x488F00` on the scripts (`0x489BB0`), not the lasting store, changed here | The stock script that sets it (`mpg_events` in `mp_game.h`), run with `0x4895A0` (protocol 9) |
| Float | A script global's name | Its value | Not yet | Not yet |
| Level | `02_STREETS_ONE`: a level a player went on to | That player's slot + 1 | The game opened the level's file (`mpg_level_file`) and the player is in it | The menu's level select (`0x40EA10`), after 15 seconds (protocol 8) |
| Command | `01_HOUSE/357/SP_TOP_STEPS_01`: the level, the game's number for a script function and the object | The function's number argument; two of them in the low and high 16 bits | A level script's call, caught at the dispatcher (`0x608BC0`) | The same call through the dispatcher, with a context of its own (protocol 10, #230) |
| Script run | `01_HOUSE/01_HOUSE/Under/Collapse_Stairs.hfs`: the level and a mirrored script | How many times a level object has started it, counted in each game | A level object's hook starting it (`0x4895A0` called from `0x504F7A`) | The script, with its player-only functions muted (protocol 12, #231) |

How it stays the same:

1. Every fact is a state, not a change. Setting a fact to the value it has does nothing, so a level script that runs on every computer, and kills the same character or opens the same door on each, sends nothing and moves nothing twice.
2. The host keeps the table and numbers every change. Each player is sent every fact numbered after the last one it answered for (`MSG_WORLD`, 8 facts a datagram), again every 200 ms until it answers (`MSG_WORLD_ACK`). A lost datagram is sent again, and a player who joins late gets the whole table.
3. A player's own changes go to the host the same way (`MSG_WORLD_SET`). The host gives them numbers of its own and passes them on to the others. Until the player's copy of the table has the change, it counts as that player's, so the game doesn't undo it.
4. The newest change wins. The host decides what is newest.
5. The game compares itself with the table 10 times a second (`mpg_world` in `mp_game.h`). A door remembers the state it was last seen in, so a door this player opened is a change to share, and a door that differs from the table without having moved here is a change from another player. A door this code moved is left alone for a second while it swings.
6. The level's doors are found by name in the level's objects (`0x7A4E98`, which `0x4FD170` returns): a map of name to number at `+0xC` and of number to object at `+4`, both MSVC `std::map`. A door that opens has the virtual table `0x6908B0`; fake doors and other objects named `..._DOOR` don't.

Pickups in the level (type `0x12`, found by name with `0x4FA810` on `0x4FD170`) are shared since 0.6.5 as `MP_W_TAKEN`. A pickup that was shown (`+0x5C` not zero) and no longer is was taken here, and a pickup the table says is taken is hidden with `0x51A890`, also when a script shows it again. The player who took it keeps what it gave; the others don't get it.

Since 0.6.11 (protocol 9, #200) the late events of 01 House are shared through the globals their scripts set: the yard gun battle and its slow motion (`Gun_Battle_Started`, `Corner_Cultist_Run.hfs`), the autopsy room button (`nElectrocuting`), the Yithian door (`Yith_Door_Status`, a switch), the crystal (`Crystal_Inserted`) and the gate with its cutscene (`Yithian_Cutscene_Skip`, which first brings the player to the one who opened it). A game that sees one of these globals change shares it; a game that sees another player's event plays the same script, one script a turn, in table order, and only while its player is in the level, alive and not in a menu. The game's own script then sets the global, so it isn't sent back. A switch that was turned here is left alone for 3 seconds. More events are a line each in `mpg_events`.

Since 0.6.11 (protocol 9, #202) the host chooses the difficulty on the Multiplayer page. The session file gives it as `difficulty=1` to `4` (easy, normal, hard, mythos, as the main menu's difficulty screen counts them), the host's `MSG_WELCOME` gives it to every player who joins, and each game puts it where that screen does, `+0x668` of the object `0x4B1B80` returns (`D_GetDifficultyLevel` reads it there), before the session's level starts. `GeneralPreLevelSetup.hfs` and `AISetup.hfs` read it as each level starts: the player's health loss (0.3, 0.5, 0.7, 1) and the enemies' accuracy.

Since 0.6.11 (protocol 9, #204) the host also chooses friendly fire (`friendly_fire=1` in the session file, a byte in `MSG_WELCOME`). Another player's character is a stand-in, so it never dies: a hit (`0x595560`) takes the damage off its Health (`+0x70`, the `CoCCharacterVariables` at `+0x50`) and kills it at 0, so each game keeps a stand-in's Health at 100000 and puts it back after every hit. Enemies leave stand-ins alone (CanBeAITarget `+0x90` is 0). With friendly fire off a stand-in can't be hit (Hittable `+0xC4` is 0). With it on, what this game's player took off a stand-in, as a part of its full Health (`+0xD0`), is added up for the level as `MP_W_HURT` (`<level>/<hurt slot>/<shooter slot>`, thousandths), and the hurt player's own game takes each new part as a bullet in the torso, the way `PlayerApplyDamage` does it (`0x580C90` on the wound manager `0x580730`), so the difficulty's health loss and the game's own death and reload apply. Hits from before a player came into the level, or while it was dead, aren't taken.

Since 0.6.12 (protocol 10, #203) the host can choose co-op enemies (`coop_enemies=1` in the session file, a byte in `MSG_WELCOME`). The Windows hook and DCotE Recomp catch the registry's AddCharacter (`0x5C9B20`, thiscall `(player, name, script, model)`) and pass each character a level adds to `mpg_character_added`. 1.5 seconds later its startup script has set Friendly (`+0x88`) and CanBeAITarget (`+0x90`): an enemy (Friendly 0, CanBeAITarget 1) that is alive gets a second one, named after it with a `+` (so `MP_W_DEAD` shares its death like any other), with a model of the same type and variant (the level's model table, registry `+0x5BC0`, 40 bytes each) named the same way, and the same startup script. The second one is active while the first is (the registry's active list at `+0x5A20`, count at `+0x5AE8`) and, once both are, is teleported 60 units beside the first. Room for the other players' characters is kept: no second enemy when it would leave fewer than 4 models or character slots. Not yet checked in a real session: scripts that move a named enemy move only the first one, and a second one put beside a wall may start inside it.

Since 0.6.12 (#226) each game checks the ground under every stand-in and second enemy each frame. A character's actor (`[[char+0x168]]`) keeps its navigation mesh index at `+4`, into the game's mesh table (`[0x78E124]`: entries at `+0`, count at `+0xC`). When the index is -1 or its mesh is gone, as after the yard slow motion or the collapsing stairs, the game's own move code crashes at `0x4A6FD4` on its next update, so the stand-in is taken out at once and made again where its player is, and a second enemy is taken out for good.

Since 0.6.12 (#227) `Disable_Police1Action`, which the policeman's talk on 01 House's top steps sets, is a once event: when one player has talked to him, every other game lifts the barrier he lifts (static object `SP_TOP_STEPS_01`) without playing his talk, a moment after any other event's script.

Since 0.6.12 (protocol 10, #230) what level scripts set to the level's objects is shared: barriers (`SetStaticPhysicsCollidable`), triggers, use points (`EnableActionNode`), ladders, door bolts, culled shapes, lights, particles and the other functions in `mpg_world_commands` (43 of them). The Windows hook and DCotE Recomp catch every call at the script functions' dispatcher (`0x608BC0`, cdecl `(number, script context)`). The arguments are values on the context's stack (`+0xC`, count at `+0x8C`, the last argument on top): a type byte (1 float, 2 int, 3 string) and 4 bytes. The calling script's object is at `+0xBC`, its name at its start. Once the level has run for 8 seconds (its own start sets every object, the same in each game), a change is shared as `MP_W_CMD`, and a game whose object isn't so calls the same function: values from the scripts' own (`0x5AE060`, copied with `0x5B16E0`, freed with `0x5AE0F0` on `0x8AA554`) on a stack of its own. Not shared: what a script this code started sets (an event's script played here), a change made before this game caught up with the world, and an object set more than 6 times in 10 seconds (a flicker). The dispatcher's numbers are the game's own, not the script compiler's (sucklead's `functiontable.csv`): compiled scripts use the compiler's numbers, and the game turns them into its own when it starts, through `Scripts/FunctionTable.bin` (a 24-byte header `100, 206, 0, 0, 760, 0`, then 760 entries of 5 bytes: type 6, the game's number and the argument count, each 16 bits), which `CoCScriptStore::Create` loads into the value table at `[0x8AA550]`. A compiled script's function push (an index below its file's base, 760) reads that table. Keys run to 95 characters now (`MP_KEY`), for names such as `*REMOVEINSTATIC*NOFOG_$PARENT_CULTIST_BLOOD_PUDDLE`.

Since 0.7.1 (protocol 12, #231) a few scripts that a level object starts in one player's game are played in every game (`mpg_mirrored`): in 01 House the steps that collapse and the beam that falls under the house, the cultist shot at the bedroom window, and the guard's follow event. Every level object runs its hook script through `0x504F50` (thiscall on a hook entry), which calls the scripts' `0x4895A0` (thiscall `(path)`) from `0x504F75`; the Windows hook (a detour of `0x4895A0`'s first 6 bytes, `_ReturnAddress()`) and DCotE Recomp (a patch at `0x4895A0`, `[esp]`) catch the calls whose return address is `0x504F7A`. Each game counts how many times it ran each mirrored script, from 8 seconds into the level, and shares the count as `MP_W_RAN`; a game whose count is lower runs the script once more (at most every half second), so two players who set it off at once play it once each. While a script this code started runs, its calls of the 124 player-only functions (`mpg_muted`: the camera, input, moves, screen effects, damage, sanity, from the script survey's list, numbered as `FunctionTable.bin` maps them) do nothing: the dispatcher hook takes the call's arguments off the context's stack, frees them, and returns a new value of 0, or 1.0 for `D_PlayerMoveExt` and `D_PlayerRotateExt`, whose result the script waits on. `PlayerSay` isn't one of the dispatcher's, and both players are Jack, so his line is heard in each game. The world's commands wait 1.5 seconds after a mirrored script starts, so it reads the guard globals (`Follow_Counter`) as the first game's did. What a mirrored script sets isn't shared again. The scripts that a mirrored script starts in turn aren't followed yet.

Since 0.6.12 (#232) the scripts' world globals go the same way: `SetGlobalInt` (the game's 210), `SetGlobalIntArrayEntry` (414, shared per entry as `<array>[<index>]`) and `SetGlobalIntPersistent` (660, kept across levels under the level `*`). What one player's scripts decided (`Cultist1_Dead`, `Crystal_Inserted`) is what the other players' scripts read. A global whose name is a player's own stays in that game: names with speech, sound, snd, handle, phrase, music, sanity, insan, skip, camera, input, instruction, playing, subtitle, whisper, debug, hint, volume, fade or breath in them (`mpg_global_mine`, the same words the script survey uses). Float and point globals aren't shared yet; they are mostly timers and positions. Story items the scripts hand out weren't found in the level scripts we have (`D_AddPlayerWeaponItem` only gives the starting weapons, in every game).

Not shared yet: float and point globals, a character's health, a death played by a script without `CoCCharacterDeath` (some story deaths), and the player's own death. Each is a new type in the same table: a way to see it in the game and a way to make it happen.

### Testing

- `tests/multiplayer_test.c` checks the protocol over real sockets and the game logic against a stand-in for the game. CI runs it on Windows, macOS and Linux.
- `tests/multiplayer_bot.c` is a player without a game: it joins a host (`multiplayer_bot 127.0.0.1 60`) and walks the street of 01 House back and forth. The host's log (`Log=1`) shows where its character is every 5 seconds and how far from the bot, so following can be checked with one game. Two copies of the game also run side by side on one Windows PC, one hosting and one joining `127.0.0.1`.

### Status and Next Steps

Last updated with Launcher 0.7.0 and DCotE Recomp 1.6.0-33, protocol version 11.

0.6.5 uses protocol 7 on all platforms, and 0.6.6 to 0.6.9 keep it. 0.6.10 uses protocol 8 (the next level together). 0.6.11 uses protocol 9 (01 House's late events). 0.6.12 moved the game to protocol 10 (co-op enemies and shared world commands), and 0.6.13 updated the Windows, macOS and Linux launchers' Join check to protocol 10 (#235). 0.7.0 moves to protocol 11: up to 8 players, host **Allow Mods** enforcement (off by default, temporarily disabling mod packs on the host and joining players and refusing modded clients via `REFUSE_MODS`), multi-map selection, all documented competitive, horde and extraction modes (Deathmatch, Team Deathmatch, Elimination, Relic Hunt, Relic Keeper, Zones, Contagion, Hunted, Tribute, Bloodthirst, Raid, Last Stand, Escape from Innsmouth), and jump/death movement flags (#186), so every player needs 0.7.0. 0.7.1 moves to protocol 12 (#231, level scripts played in every game), so every player needs 0.7.1. Any player, host or guest, can select **Teleport to Player** on the Multiplayer page or press **F10** in the game (`mpg_catchup_target` in `mp_game.h`). The game uses a recently occupied position of another player and skips a player who is falling or hasn't been heard from for over a second. With more than two players, each use goes on to the next player in slot order. The back door and hatch use shared one-time events. The receiving game runs the matching stock scene script. At the hatch it also plays the stair animation and disables the old stair collision without applying the original force to the guest.

A player whose game hears nothing from the host for 5 seconds (a long load or lost traffic) gives it up and joins again, and the host keeps it in the same slot. Since 0.6.4 the host follows that player's world acknowledgement down to what its fresh copy holds, and the player takes the host's count for its own changes, so doors, deaths and keys keep flowing both ways (`MSG_WORLD_ACK` in `mp_net.h`, checked by `test_world_rejoin`).

Door locks synchronize separately from door movement. The runtime applies the latest lock state first, then uses the game's forced open or close path. The study and library keys and the cultists' meeting notes are shared once. The matching key pickup is disabled and spending a key removes it from each player's inventory. Since 0.6.5 every other pickup in the level, such as ammunition and medical supplies, is gone for everyone once one player takes it. Only that player gets it. Two-player in-game checks for these changes are tracked in [#187](https://github.com/coreydwillis/DCotE-Launcher/issues/187), [#188](https://github.com/coreydwillis/DCotE-Launcher/issues/188), and [#189](https://github.com/coreydwillis/DCotE-Launcher/issues/189).

| Part | Status |
|---|---|
| Connecting, Mac host and Windows player on one local network | Works between two real computers |
| Movement and where each player looks | Works between two real computers. Since 0.6.5 a standing player's character gets one stop order and then none, for the jitter in #185 (not yet checked in a real session) |
| Doors that open and close | Works between two real computers |
| Deaths | Checked with game copies and the test player only |
| The host waits at the main menu for a player | Checked with game copies only. Since 0.6.6 Windows shows a line saying so (`ops.notice`, drawn by `draw_notice` in `cochd.c`). Since 0.6.7 (DCotE Recomp 1.6.0-21) macOS draws it too (`rt_cocoa_notice` in `cocoa32.m`), and since 0.6.11 (DCotE Recomp 1.6.0-27) Linux draws it over the picture too (`notice_apply` in the Recomp's `linux/d3d9_draw.h`; before, it went into the window's title) (#190, #207) |
| A player joins or leaves, the host stops answering | Since 0.6.7 the game says so on the screen for 6 seconds (`mpg_players` in `mp_game.h`, #197). Checked with game copies only |
| The first door in 01 House | Works between two real computers: once it closes, the player left outside is teleported through (#189) |
| The hatch scene in 01 House | No longer crashes (real computers). The closing hatch shuts out the player left above (#189) |
| The level after 01 House | Crashed the game until 0.6.8: the other player's character was made with 01 House's startup script. Since 0.6.8 the game's level file opens (`mpg_level_file` in `mp_game.h`) say which level loads, and a level without a character for other players gets none (#201). Players don't see each other there yet. The game keeps the player's character while it loads the next level, so until 0.6.10 the level change went unnoticed: the freed level's doors were shared as closed and its pickups as taken, and the character was made again with 01 House's script, which crashed the next level. Since 0.6.10 (`mpg_check_level`, `mpg_objects_changed`) the next level's file opening, the level's objects going away, a freed door or four changes at once mean the level is going away: nothing is shared and nobody appears until the next level is there. Since 0.6.10 (protocol 8, `mpg_follow_level`) a level a player goes on to is shared as `MP_W_LEVEL`, and a game that has been in its level for 15 seconds, 15 seconds after another player went on to a level this player hasn't been in, starts that level the way the session's first level starts (the menu's level select, `0x40EA10`). Only forward, and once per level. Not yet checked in a real session: whether the level select works from inside a level |
| 01 House's late events (yard gun battle, autopsy button, Yithian door, crystal, gate) | Since 0.6.11 (#200). Checked against a stand-in for the game only |
| What level scripts set to objects (barriers, triggers, use points, ladders) | Since 0.6.12 (#230). Checked against a stand-in for the game only |
| The scripts' world globals (who's dead, what's been done, persistent story globals) | Since 0.6.12 (#232). Checked against a stand-in for the game only |
| Linux in a real session, 3 or 4 players, over the internet | Not tried |

Open work, in the order it should be picked up:

| Issue | What | Where to start |
|---|---|---|
| [#184](https://github.com/coreydwillis/DCotE-Launcher/issues/184) | Host and Join right after an update started the original game (Windows). 0.6.9 starts the game the same way for all three buttons and checks the fixes with CoCHD.asi's markers | Confirm with a player's `Engine\launcher-start.log`; `Play`, `StartGame` and `CheckHook` in `src/launcher/LauncherForm.cs` |
| [#185](https://github.com/coreydwillis/DCotE-Launcher/issues/185) | Standing players look jittery and blurry | 0.6.5 stops the walk once (`MPG_STOP_MS` in `mpg_drive`). If it still jitters, look at `mpg_face` |
| [#189](https://github.com/coreydwillis/DCotE-Launcher/issues/189) | Events that close the way behind one player shut the others out | The 01 House scripts for the first door and the hatch; teleport with `0x5BD5F0` on the player's mover |
| [#187](https://github.com/coreydwillis/DCotE-Launcher/issues/187) | Locked doors aren't shared | A new fact type next to Door in `mpg_world_doors` |
| [#188](https://github.com/coreydwillis/DCotE-Launcher/issues/188) | Picked-up items: 0.6.5 hides a taken pickup for everyone | A two-player check; giving the item to every player would need the inventory call |
| [#190](https://github.com/coreydwillis/DCotE-Launcher/issues/190) | macOS and Linux don't show the waiting line yet | `notice` in `CoC-Recomp/multiplayer.c` is `NULL`: draw the text in the runtime's Present |
| [#203](https://github.com/coreydwillis/DCotE-Launcher/issues/203) | More enemies in co-op: 0.6.12 makes a second of each enemy, with a host switch | Two players in a combat level such as 07 Esoteric Order: `mpg_coop_enemies` in `mp_game.h`; whether `GS_nMaxNumCharactersActiveAtOnce` (8, `AISetup.hfs`) holds the second ones back |
| [#226](https://github.com/coreydwillis/DCotE-Launcher/issues/226) | Crash at `004A6FD4` after the yard slow motion and after the stairs collapse: 0.6.12 takes out a character whose ground is gone | Two players past both spots in 01 House: `mpg_nav_ok` in `mp_game.h`; a crash in the same frame as the ground goes is still possible |
| [#227](https://github.com/coreydwillis/DCotE-Launcher/issues/227) | Talking to the cop cleared the barrier only for the talker: 0.6.12 lifts it for everyone | Two players, one talks to the policeman on the top steps: the `Disable_Police1Action` entry in `mpg_events` |
| [#204](https://github.com/coreydwillis/DCotE-Launcher/issues/204) | Friendly fire that hurts, with a host switch: 0.6.11 makes it | Two players, friendly fire on and off: `mpg_friendly_fire` in `mp_game.h`; how a death from it should go on is still open |
| [#186](https://github.com/coreydwillis/DCotE-Launcher/issues/186) | Jumping, crouching and other moves aren't shown | New flags in `MpState` (a new protocol version) |

The wider plan (modes, maps, servers) is in #162, and the launcher page in #163.

### Making a Change

1. Change the shared code in `src/multiplayer` here, and add a test to `tests/multiplayer_test.c`. Build with `build.ps1` and run the tests.
2. When the datagrams change, raise `MP_VERSION` in `mp_net.h`, and update the protocol constant in all three launchers (`src/launcher/MultiplayerPage.cs`, `platforms/linux/dcote_launcher/core/tools.py`, `platforms/macos/Sources/LauncherCore/HostCheck.swift`), so older versions are refused with a reason instead of misreading. `tests/shared_sources_test.ps1` checks that they all match.
3. Copy `mp_net.h` and `mp_game.h` to `CoC-Recomp/` in DCotE Recomp, with any new calls it needs in `CoC-Recomp/multiplayer.c` and `patches.txt`. Open both PRs. Merge DCotE Recomp's first, then run the launcher PR's shared-sources check again.
4. Check on Windows with two game copies (host, and join `127.0.0.1`) or one copy and `tests/multiplayer_bot.c`, with `Log=1` in the copies' `CoCHD.ini`. Never on the real install. Screen captures of the game come back black on the development PC, so ask a player to look.
5. Ask players for `multiplayer.log` from every computer (next to `CoCMainWin32.exe`, or the `Engine` folder on macOS and Linux). Each Host or Join replaces it. A crash on Windows leaves a minidump in `%LOCALAPPDATA%\CrashDumps`.
6. To release: raise DCotE Recomp's `VERSION`, publish its pre-release from main's Build (macOS) and Linux workflow files, and put the new version and checksums in `platforms/macos/recomp.json` and `platforms/linux/recomp.json` here. Then raise the launcher's version everywhere it is written (`git grep` the old one) with a line in `README.txt`, and run the Release workflow. Every player needs the same launcher version.

To share something new in the world, add a fact type: a way to see it in the game, a way to make it happen, and a key that is the same on every computer (the level and an object's name). Keep it a state, so a script that does the same on every computer sends nothing. Add it to the `MP_W_` types in `mp_net.h` and raise `MP_VERSION`: older versions drop facts of a type they don't know.

### What Other Projects Do

These open-source projects add multiplayer to single-player games. The preview follows their common choices.

| Project | What it shows |
|---|---|
| [TES3MP](https://github.com/TES3MP/TES3MP) (Morrowind) | Other players are real characters of the engine, driven by its own movement, so it animates them. A server checks versions when players join |
| [JustAddMP](https://github.com/JustAddMP/core) | One core for many games, with a small part per game that reads and moves its characters |
| [FO4_Wrld](https://github.com/ThePie88/FO4_Wrld) (Fallout 4) | Its own UDP protocol. Positions are smoothed between updates and snap when far off |
| [CoopAndreas](https://github.com/Tornamic/CoopAndreas) (GTA San Andreas) | ENet, with the host passing everything on |
| [sm64coopdx](https://github.com/coop-deluxe/sm64coopdx) (Super Mario 64) | Built from a recompiled game on Windows, macOS and Linux, as DCotE Recomp is |
| [psycoopdx](https://github.com/coreydwillis/psycoopdx) (Psychonauts) | Room codes, NAT traversal and an encrypted relay on one small server, an in-game overlay with chat and commands, co-op saves and revive. See [Multiplayer Ideas from psycoopdx](multiplayer-ideas.md) |
| [Skyrim Together](https://github.com/tiltedphoques/TiltedEvolution), [Nitrox](https://deepwiki.com/SubnauticaNitrox/Nitrox), [Multi Theft Auto](https://en.wikipedia.org/wiki/Multi_Theft_Auto) | Server-led games that send what changed, and keep each player's own saves out of the session |

## Platform baseline

| Project | Current role | Multiplayer implication |
|---|---|---|
| DCoTE Launcher | Windows 10/11 launches the original GOG or Steam game with the game hook. The SwiftUI launcher on Apple silicon macOS 26+ and GTK launcher on x86-64 Linux package and start DCoTE Recomp. | Use the launcher for Host, Join, map selection and compatibility checks. Windows needs a game-hook adapter. GOG 1.0(A) is the common first target. |
| DCoTE Recomp | Runs the supported GOG game natively on Apple silicon with Metal and on Linux with SDL3 and DXVK. The Bazzite Flatpak game path has been exercised. Broader Linux validation is still tracked. | Put native gameplay hooks and simulation integration here. Confirm playable headless operation separately from the existing diagnostics. |
| DCoTE Mod Studio | Windows, macOS, and Linux editor and CLI. Levels can inspect original maps and author data-only mod packs. Native Run uses Recomp. The SteamOS/Bazzite Studio Flatpak can bundle its own copy of Recomp. | Use Levels to place spawn points, pickups, and boundaries and validate multiplayer overlays. Test sandbox paths and matching runtime versions. |

Sources for platform status are the [Launcher README](https://github.com/coreydwillis/DCotE-Launcher), [Mod Studio platform guide](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/macos-linux.md), [Recomp README](https://github.com/coreydwillis/DCotE-Recomp), and the [Linux game test report](https://github.com/coreydwillis/DCotE-Launcher/issues/129). The planned modes, characters and rules are in [Multiplayer Modes](multiplayer-modes.md).

## Where the code belongs

- **Launcher** owns setup, Host and Join, rules/map selection, release compatibility, and connection diagnostics. Each existing frontend can launch the game with a common session descriptor. Start with a CLI path so the Windows, SwiftUI, and GTK screens can follow once the game connection works.
- **Recomp and the Windows game hook** own input, world simulation, entity lifetime, save boundaries, and replication. Keep engine-specific calls and structures behind a narrow adapter. Test the same original game data through both adapters early.
- **Mod Studio** owns map authoring and validation. Reuse original level geometry from each player's installation. A versioned overlay describes the playable area, spawn transforms, pickups, supported interactions, script policy, and content requirements.
- **Shared networking code** starts as a small, asset-free C/C++ module with a stable C-facing boundary. Once Windows and Recomp both consume it, move transport, serialization and protocol tests to an independently licensed repository if a single shared package reduces releases and synchronization work. Keep runtime-specific bindings with their engines. A separate lobby application or engine fork would add deployment work before the core feasibility question is answered.

## Transport and hosting

Use [GameNetworkingSockets](https://github.com/ValveSoftware/GameNetworkingSockets), the open-source part of Steam's networking. It's the only option here that is free, works for GOG and Steam copies alike, and builds for all three systems, including the 32-bit Windows game. Steam's own service isn't an option for a mod without its own place on Steam.

| Option | Cost and license | 32-bit Windows, Apple silicon, Linux | Connects players without port forwarding | Fit |
|---|---|---|---|---|
| GameNetworkingSockets 1.6.1 | Free, BSD-3-Clause | Yes. Microsoft's vcpkg builds it for all three | Yes, with a small server to introduce players | **Use this.** Encrypted, reliable and fast messages, and a simulation of bad connections for tests |
| Steamworks and Steam Datagram Relay | $100 for an app ID of our own, and our own app on Steam | Yes | Yes, through Valve's relays | **No.** It needs the Steam client and an app ID. The game's app ID belongs to its publisher, and GOG players would be left out. 480 is the ID of Valve's example game |
| Epic Online Services | Free, closed source | Yes | Yes, as a service of Epic | **Possible later.** It covers only games developed by you or for you, so ask Epic about mods first. It ties the project to Epic's terms |
| [libdatachannel](https://github.com/paullouisageneau/libdatachannel) | Free, MPL-2.0 | Yes | Yes, with a small server to introduce players | **Fallback** if GameNetworkingSockets can't connect enough players. It's a web standard (WebRTC) |
| [ENet](https://github.com/lsalzman/enet) | Free, MIT | Yes | No | **Fallback** for local networks only. No encryption |
| [yojimbo](https://github.com/mas-bandwidth/yojimbo) | Free, BSD-3-Clause | Not checked | No | Made for dedicated servers. Adds nothing over the first choice |
| [iroh](https://github.com/n0-computer/iroh) | Free, Apache-2.0 | No 32-bit Windows from C | Yes, with free public relays | Can't run in the Windows hook |
| [Nakama](https://github.com/heroiclabs/nakama) | Free, Apache-2.0 | Has no C or C++ client listed | Not its job | Accounts, parties and matchmaking, if public play ever needs them. Needs a server and a database |

### Steps

1. **Local network and direct address.** Built in [the preview](#the-preview) with a small UDP protocol of our own, so no library is needed yet. A player hosts, the others enter the address. For the internet, the host forwards one UDP port or the group uses a free VPN such as Tailscale. No server of ours.
2. **Invite codes.** The host gets a short code to share, and no port forwarding is needed. GameNetworkingSockets connects the players directly. This needs a small server that passes on a few messages at the start, and a public STUN server so each player learns their own address. Game data doesn't go through it.
3. **A relay for the rest.** Some routers refuse direct connections. A TURN relay passes on the encrypted game data for them. [Cloudflare's](https://developers.cloudflare.com/realtime/turn/faq/) is free up to 1,000 GB, or a community member can run the open-source [coturn](https://github.com/coturn/coturn).
4. **Dedicated servers** on Linux, before public competitive matches and public raids. Their owners share an address, so they need neither codes nor a relay.

Steps 2 and 3 need an account with a hosting service and someone who looks after it. Decide that after step 1 is fun to play. Joining has to keep working without those servers, so a match never depends on them.

For public testing, define how a server proves who it is and how private matches check who joins. Encryption alone does neither.

Sources: [GameNetworkingSockets peer-to-peer notes](https://github.com/ValveSoftware/GameNetworkingSockets/blob/master/README_P2P.md) · [Steam Datagram Relay](https://partner.steamgames.com/doc/features/multiplayer/steamdatagramrelay) · [Steamworks API](https://partner.steamgames.com/doc/sdk/api) · [Steam app fee](https://partner.steamgames.com/doc/gettingstarted/appfee) · [Epic's developer agreement](https://onlineservices.epicgames.com/services/terms/agreements) · [Epic on Windows](https://dev.epicgames.com/docs/epic-online-services/platforms/windows)

## Simulation and protocol

1. **Prove the second actor.** Find level-ready, spawn/despawn, collision, input, animation, camera, inventory, damage, and save hooks. Demonstrate independent local and remote movement, camera and HUD ownership, and repeatable spawn/reset on one level. Mod Studio character spawning is useful for a visible proxy, and player control is a separate milestone.
2. **Give the host final authority.** Clients send sequenced inputs. The host owns world simulation, actors, physics interactions, AI, shots, damage, pickups, and scoring. Clients interpolate remote actors and reconcile their local movement against host snapshots. Keep the host simulation clock independent of render rate where the engine supports it. Start measuring at a known-good 60 Hz engine baseline with roughly 20 snapshots per second and adjust after profiling. Avoid requiring the original engine to produce identical simulation results on every CPU and OS. [Snapshot interpolation](https://gafferongames.com/post/snapshot_interpolation/)
3. **Separate message types.** Use reliable messages for join, ready, spawn/despawn, map transition, objectives, and final results. Use sequenced, disposable updates for transforms and time-sensitive inputs. Use stable per-session entity IDs, input sequence/tick acknowledgement, bounded messages, and explicit read validation. Use occasional full snapshots or an explicit resync path for reconnects. Defer shooter rewind until hit consistency is measured, then bound the amount of rewind the server accepts.
4. **Check compatibility before load.** The handshake includes protocol and adapter compatibility versions, supported game build, map ID, mode, and a digest of gameplay-affecting assets and rules. Cosmetic settings may be local if tested to have no gameplay effect. Enforce mod agreement and disable local cheats for competitive sessions. On a mismatch, show the component that differs. Keep credentials outside command lines and logs, and use separate writable session state and save paths.

## First modes and maps

| Mode | Initial scope | Later scope |
|---|---|---|
| Free-for-all deathmatch | A two-player vertical slice on `01_HOUSE`, followed by 2–16 player support where the arena cap allows it. Add spawn points, a starting pistol, weapon and healing pickups, respawns, a scoreboard, and timed or score-limited rounds. | Team Deathmatch, expanded rotation and dedicated hosting for public matches. |
| Co-op | Two players in a self-contained scenario. One shared objective, a host-driven AI encounter, doors, pickups and a shared checkpoint. | Adapt campaign chapters individually after auditing Jack-only references, dialogues, cinematics, quest items, scripted deaths and transitions. |
| Additional competitive modes | Reuse the same character select, arena data, pickups and vote flow. Each mode defines its teams, scoring, spawn policy, end conditions and required arena objects. | Evaluate elimination rounds and original objectives built around DCoTE locations and items, such as retrieving a relic and holding an extraction point. |

The host should eventually be able to choose every stock map. Start with `01_HOUSE`, then evaluate Innsmouth Town Square (`02_STREETS_ONE_PT1`), Jail Break (`04_JAIL_BREAK`) and the remaining maps. List verified map and mode combinations in Host. Record maps awaiting authoring or validation in the arena catalog. Town Square's map family lacks some AI combat-position data, so test it as an AI-free arena before considering a co-op scenario there. [Level scripts and split maps](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/studio/levels.md) · [Recomp combat-position fix](https://github.com/coreydwillis/DCotE-Recomp/pull/16)

A deathmatch overlay loads the stock map directly, bounds the arena and controls which campaign triggers can run. Round startup and reset must work independently of campaign progress. Use the map's authoring data for stable map and character IDs, compatible modes, team starts, weapon and healing placements, and objective markers. Load geometry and models from each player's installed copy.

Give each arena a tested player cap within the 2–16 range. A small layout can serve duels, but the first deathmatch release needs at least one stock-map arena validated for 16 concurrent players. Test spawn spacing, traffic through chokepoints, and pickup availability at full occupancy. Count a playing listen host toward the cap. A dedicated server uses no player slot.

Co-op should first use a listen host with a persistent checkpoint owned by the host. Both players should see each interaction and objective update once. A guest disconnect must not strand a key item or trigger. At a party wipe, reload the shared checkpoint. If the host leaves, end the session cleanly and resume from that checkpoint after hosting again. Host migration and playing the full unmodified campaign are later decisions.

## Match flow

1. **Host.** Choose an opening map and mode, set a round limit and select the map and mode pool for later rounds. The launcher lists combinations supported by the current build. The runtime checks compatibility and capacity before admitting a player.
2. **Choose a character.** Before each round, every player picks from the selected map's roster. The host validates the selection. The first competitive slice uses equal gameplay stats and allows duplicate picks. Ask players to choose again when the map changes.
3. **Spawn and play.** A fresh spawn starts with the standard pistol and its starting ammo, including deathmatch respawns. Maps provide weapon and healing pickups. The host resolves simultaneous grabs, applies the pickup once, and replicates depletion and any configured respawn. Co-op checkpoint recovery restores the saved shared inventory and world state.
4. **Vote after the results.** Show eligible map and mode combinations so the winning choices always work together. Each connected player, including a playing host, can cast one vote and change it until the timer closes. Use the configured rotation to break ties or advance when nobody votes. On a single-map build, offer mode choices when available. Later votes can include approved rules presets.
5. **Start the next round.** Keep the lobby together, show the winning configuration, revalidate capacity and content, load the map and reset round state. Repeat character selection and verify that no previous-round scores, inventories or pickups carry over. [Round flow and voting](https://github.com/coreydwillis/DCotE-Recomp/issues/22)

## Gates and ownership

| Gate | What must be demonstrated | Tracker |
|---|---|---|
| Runtime feasibility | Two independent actors, a level that loads and resets, isolated camera and save state, and a written decision on headless feasibility. | [Runtime adapter](https://github.com/coreydwillis/DCotE-Recomp/issues/18) |
| Cross-platform link | Windows x86 client and Linux x86-64 runtime exchange data on a common protocol, followed by macOS arm64. Version mismatch fails before map load. | [Transport and protocol](https://github.com/coreydwillis/DCotE-Recomp/issues/17) |
| First map | A stock map starts from supplied game data and loads the same data-only overlay on each supported runtime. Play area, collision, starts, and exits validate. At least one arena supports a full 16-player match. | [Mod Studio tooling](https://github.com/coreydwillis/DCoTE-mods/issues/80) |
| Playable deathmatch | Start with a two-player round, then test 4, 8 and 16 players. At 16, complete a round and rematch with consistent score, pickups, and respawns. Check capacity rejection for a 17th player and reconnect when a slot opens. | [Deathmatch](https://github.com/coreydwillis/DCotE-Recomp/issues/21) |
| Match rotation | Start with one map and one mode. Add a second map and mode to verify character rosters, host selection, voting, ties, empty ballots and a complete round transition on the same connection. | [Round flow and voting](https://github.com/coreydwillis/DCotE-Recomp/issues/22) |
| Playable co-op | Two players advance and finish the same objective, recover from a wipe, and reconnect without duplicating rewards or touching campaign saves. | [Co-op](https://github.com/coreydwillis/DCotE-Recomp/issues/19) |
| User-facing flow | Host and Join work from the native launcher and CLI, with an understandable failure for incompatible data or runtime. | [Launcher](https://github.com/coreydwillis/DCotE-Launcher/issues/163) |
| Cross-play validation | Test every mixed OS pair, at least one same-platform pair for each OS, and Linux Flatpak. Soak deathmatch with 16 players and co-op with two. For a first WAN test, try 100 ms round-trip time, 20 ms jitter and 2% packet loss. Record host tick timing, CPU, bandwidth, and disconnects. Prove a dedicated server can run unattended before public competition. | [Hosting and release gates](https://github.com/coreydwillis/DCotE-Recomp/issues/20) |

Each player and server operator supplies a supported copy of the game. Distribute project code, protocol data, and original overlay definitions. Keep stock maps, audio, textures, executables and generated native game code on the owner's system. Recomp currently documents its framework as MIT and notes that CoC-Recomp and MTSR lack a stated license. Confirm upstream permission and distribution terms before publishing any new Recomp-derived multiplayer runtime or server package. [Recomp licensing notes](https://github.com/coreydwillis/DCotE-Recomp#readme)
