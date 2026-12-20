# Multiplayer Ideas from psycoopdx

> What DCoTE multiplayer can take from [psycoopdx](https://github.com/coreydwillis/psycoopdx), the online multiplayer mod for the original *Psychonauts*, and the issues filed for each idea.

psycoopdx was reviewed in December 2026 at commit `2f2ad1f`, against Launcher 0.7.1 (protocol 12) and DCotE Recomp 1.6.0-36. Its design follows [sm64coopdx](https://github.com/coop-deluxe/sm64coopdx): independent levels, a host per level, shared progress and Lua mods. For the current DCoTE design, see [Multiplayer Design](multiplayer.md).

## The Ideas, in Order

| Issue | Idea | Payoff | Effort |
|---|---|---|---|
| [#244](https://github.com/coreydwillis/DCotE-Launcher/issues/244) | Play online without port forwarding, with room codes and a public lobby list on the PsyNet server | Very high | Medium to high |
| [#245](https://github.com/coreydwillis/DCotE-Launcher/issues/245) | Find games on the local network without typing an address | High | Low |
| [#246](https://github.com/coreydwillis/DCotE-Launcher/issues/246) | An in-game overlay: HUD panels, an event feed, a roster and a quick menu | High | Medium |
| [#247](https://github.com/coreydwillis/DCotE-Launcher/issues/247) | In-game chat with commands, and host kick, ban and lock | High, needed before a public list | Medium |
| [#248](https://github.com/coreydwillis/DCotE-Launcher/issues/248) | Co-op saves, so a group can stop and pick up the shared world later | High | Medium |
| [#249](https://github.com/coreydwillis/DCotE-Launcher/issues/249) | Co-op downed and revive, instead of dying alone | High | Unknown: needs a check in the game first |

## How the Two Designs Compare

| Area | psycoopdx | DCoTE |
|---|---|---|
| Who decides | The lowest slot in each level runs that level's doors, pickups, NPCs and enemies, and hands over when it leaves | One host keeps the world table for every level. Each game runs its own enemies |
| Levels | Players can be in different levels. Characters show only for players in your level | Everyone follows to the next level after 15 seconds. Other players show only in 01 House |
| Movement | 30 states a second, interpolated | 20 states a second, 16 kept, shown 100 ms behind with the clock difference measured |
| Enemies | The level's host sends their position, facing and animation 10 times a second, and the others move their copies | Each game runs its own AI. Deaths and co-op second enemies are shared |
| Shared state | Events deduplicated by key, and a snapshot for late joiners | Numbered facts, sent again until each player answers |
| Finding a game | LAN broadcasts, address codes, room codes, a public list, invite strings and links | Type the host's address |
| Internet | Direct connections through libjuice (ICE), and an encrypted relay when they fail | Forward UDP 39741 or use a VPN |
| Private games | A salted password hash, unlisted rooms | None |
| In the game | Quick menu, chat with commands, roster with ping, event feed, emotes, pings, radar, photo mode | One line of text and F10 to teleport |
| Saves | Three co-op save slots for the shared world | Each player's own saves. The shared world ends with the session |
| Death in co-op | Downed for 20 seconds, revived by a teammate | The game's death screen, alone |
| Characters | 68 characters in every level, cached from the player's own game, with a picker and a fallback model | Bodies the level already has, by slot and team |
| Tests | Unit tests | Real sockets on all three systems in CI, and a bot player |

Keep the DCoTE world table, refusals with a reason, the PING before Join and the tests. They are stronger than psycoopdx's equivalents.

## Online Play and the Public List

psycoopdx's PsyNet server is now its own project, [psynet-server](https://github.com/coreydwillis/psynet-server), which serves more than one game. It gives short room codes, a public lobby list, STUN for direct connections and an encrypted relay for routers that refuse them. libjuice and libhydrogen are small C libraries, and psycoopdx already builds both into a 32-bit Windows game hook. That answers the worry behind picking GameNetworkingSockets in [DCotE Recomp #17](https://github.com/coreydwillis/DCotE-Recomp/issues/17), and the server already runs, so DCoTE doesn't need its own introduction server.

DCoTE's datagrams and world table stay as they are; only how they travel changes. The largest datagram (`MSG_WORLD`, about 865 bytes) fits under the relay's 2048-byte limit. The host's game registers its room from its game socket every 5 seconds, because the relay learns the route from that socket. Join by address stays for LAN and VPN players. See [#244](https://github.com/coreydwillis/DCotE-Launcher/issues/244).

psynet-server 2.0 has the game field: `REGISTER3` names the game and its protocol version, `LIST3|dcote` returns only DCoTE rooms, and each game uses its own key exchange context (its [protocol](https://github.com/coreydwillis/psynet-server/blob/main/docs/protocol.md)). A server takes a game only when its operator adds it to `PSYNET_GAMES`; otherwise it answers `UNSUPPORTED_GAME`, and the game and launchers say so. Each launcher lists rooms for `dcote`, greys out rooms with another protocol version, a password or no free place, and ships the server address as a default the player can change. DCoTE uses the relay only for now; direct connections through STUN can come later. What was built is in [Multiplayer Design](multiplayer.md#online-rooms).

Two costs to keep in mind: when a direct path fails, DCoTE traffic goes through the server, and the server's operator can see room codes, names and addresses.

## The In-Game Overlay

psycoopdx builds plain state structs (HUD, feed, roster, menu, chat) in one place every frame, and small renderers only draw them. While a menu or chat is open, it blocks the game's controls. Its quick menu has about 65 actions that change with the role and mode, including every host rule, so the host can change rules in the game and not only in the launcher.

For DCoTE, `mp_game.h` builds the same kind of struct in place of the one `ops.notice` line. CoCHD.asi grows the GDI-into-texture code that draws the notice today, and DCotE Recomp does the same on Metal and Linux. CoCHD.asi already hooks DirectInput's `GetDeviceState` for the pad, so it can return empty keyboard and mouse states while a menu is open. See [#246](https://github.com/coreydwillis/DCotE-Launcher/issues/246) and [#247](https://github.com/coreydwillis/DCotE-Launcher/issues/247).

## Items, Progress and Saves

psycoopdx takes a collectible away for everyone, but merges the progress it gives for the whole group, by a fixed rule per field (bitwise OR for masks, the highest value for counts). Quest items go to every player with a toast and a sound. Combat events (enemy damage, healing, downed and revived) go only to players in the same level and are never saved.

DCoTE already shares story items and keys. For ammo and medical supplies, a host setting could choose between "first come" (today) and "everyone gets one", where each game keeps its own copy. That is part of [#188](https://github.com/coreydwillis/DCotE-Launcher/issues/188). The world table is already a list of keyed facts, so saving it for the next session is mostly a dump and a load. See [#248](https://github.com/coreydwillis/DCotE-Launcher/issues/248).

## Characters

psycoopdx reads 68 characters' meshes, textures and animations from the player's own game on first run and caches them where every level can load them. A player's character is a model without physics that follows the player's movement. When a chosen model isn't available, it falls back to a model that's in almost every level, then a tinted Raz, so nobody is ever invisible. Players pick in the launcher, with portraits from their own game, or in the game with F6, `/char` or the menu.

DCoTE's plan already matches this: the roster in [DCotE Recomp #24](https://github.com/coreydwillis/DCotE-Recomp/issues/24), choosing in [DCotE Recomp #22](https://github.com/coreydwillis/DCotE-Recomp/issues/22), and bodies from other levels in [Mod Studio #38](https://github.com/coreydwillis/DCoTE-mods/issues/38). Three details to add when that work starts:

1. Send each player's chosen body in the join and the roster, and fall back by a fixed chain: the chosen body if the level has it, then a body the level has (`mpg_pick_donor`), then police.
2. Take launcher portraits from the player's own game files, so nothing copyrighted ships.
3. On first run, copy the bodies the roster needs from the player's own install to where every level can load them.

## Later Ideas

- **Enemies run by one player per level.** psycoopdx has the level's host run the AI and the others move their copies. In DCoTE this would keep co-op enemies, including the second enemies from #203, the same in every game. It needs a safe way to stop a character's AI and drive it like a stand-in, so it should wait until the current co-op issues are done.
- **Players in different levels.** The world table's keys already start with the level. The forced level follow could become optional.
- **Round tools.** Ready check, a synced countdown, votes for mode, map or rule, a playlist, a session leaderboard and spectating after elimination. They fit [DCotE Recomp #22](https://github.com/coreydwillis/DCotE-Recomp/issues/22) once the overlay exists. Spectating isn't in any issue yet.
- **Always-On Host.** A game left running with rotation and voting, so nobody sits at the host's keyboard. A first step toward the dedicated server in [DCotE Recomp #20](https://github.com/coreydwillis/DCotE-Recomp/issues/20).
- **Multiplayer data in mod packs.** psycoopdx has a Lua mod API. A smaller step for DCoTE is letting a Mod Studio pack add entries to `mpg_events`, `mpg_mirrored` and `mpg_world_commands`, so per-level co-op fixes don't need a new launcher build.
- **The Multiplayer page.** Join first, a card to copy the room code, a profile with name and character, and a message when the host quits or crashes.
