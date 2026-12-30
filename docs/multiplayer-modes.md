# Multiplayer Modes

> The planned modes, characters and rules for multiplayer in Call of Cthulhu: Dark Corners of the Earth.

Initial playable versions of these modes are available in Launcher 0.7.0 (protocol 11, DCotE Recomp 1.6.0-33) on the **Multiplayer** page. The [multiplayer design](multiplayer.md) covers the connection, hosting and
platforms. This page covers what players do once they're in.

There are two styles of play, built on the same characters, maps and weapons:

| | Arcade | Escape from Innsmouth |
|---|---|---|
| **Inspired by** | TimeSplitters | Escape from Tarkov |
| **Pace** | Fast rounds with respawns | One slow raid, one life |
| **Players** | 2 to 16, with bots in empty slots | 2 to 6 at first, with AI enemies |
| **Gear** | Weapon sets and pickups, reset each round | Your own, lost if you die |
| **Wounds and sanity** | Off or simple by default | On |
| **Hosting** | A player hosts | A player hosts for friends, a dedicated server for public raids |
| **Progress** | None, everything is available from the start | A stash kept by the server |

Co-op stays as planned in the [multiplayer design](multiplayer.md).

## Arcade

Pick a map, a mode, a character and a set of weapons, play a short round, then vote for the next one.

| Mode | Rule | Order |
|---|---|---|
| Deathmatch | Most kills wins | First |
| Team Deathmatch | The side with most kills wins | First |
| Elimination | A fixed number of lives, last one left wins | Second |
| Relic Hunt | Steal the other side's relic and bring it home | Second |
| Relic Keeper | Hold the relic the longest | Second |
| Zones | Score for each area your side holds | Second |
| Contagion | Tagged players join the Deep Ones, last human wins | Later |
| Hunted | Only the marked player scores, and killing them passes the mark on | Later |
| Tribute | Kills drop gold, and only collected gold scores | Later |
| Bloodthirst | Health drains, and hitting others restores it | Later |
| Raid | Attack or defend a chain of objectives, then swap | Later |
| Last Stand | Everyone together against waves of AI enemies | Later |

The host also sets the weapons, score and time limits, lives, respawn delay, friendly fire, player health, one-hit
kills and bots, and can save the set as a preset.

[Deathmatch](https://github.com/coreydwillis/DCotE-Recomp/issues/21) ·
[Arcade modes and options](https://github.com/coreydwillis/DCotE-Recomp/issues/25) ·
[Rounds and voting](https://github.com/coreydwillis/DCotE-Recomp/issues/22) ·
[Bots](https://github.com/coreydwillis/DCotE-Recomp/issues/26)

## Escape from Innsmouth

Bring gear into Innsmouth, search for valuables, and reach an exit alive. If you die or run out of time, you lose
what you carried.

- **The raid** takes 15 to 20 minutes on one part of a level. Everyone starts at the same time, far apart, alone or in
  pairs. There's no respawn.
- **Exits** are away from your start. Some are always open, some need a key or an item, and some close early. Leaving
  takes a few seconds, and a hit stops it.
- **Enemies** are the people of Innsmouth. They guard the better loot and attack any player.
- **Bodies** keep everything they carried, for whoever finds them.
- **Wounds** come from the base game: broken bones, bleeding and poison, treated with splints, sutures, bandages and
  antidotes. Treating a wound doesn't pause the game.
- **Sanity** drops as in the base game. Only the affected player sees its effects.
- **No help on screen.** No hit markers, names, kill messages or map, like the base game's empty screen.
- **A free kit** with a revolver, a few rounds and a bandage is always available, so a losing streak never locks
  anyone out. A small safe pocket keeps one or two small items when you die.
- **The stash** belongs to the server that runs the raid, and each server has its own. A player who hosts can change
  their own stash, which is fine between friends. Public raids need a dedicated server.
- **If the host crashes,** the raid is canceled and everyone gets back what they brought. If one player disconnects,
  their body stays for a short time so they can come back to it.

[Raids](https://github.com/coreydwillis/DCotE-Recomp/issues/27) ·
[Gear, loot and wounds](https://github.com/coreydwillis/DCotE-Recomp/issues/28) ·
[Stash](https://github.com/coreydwillis/DCotE-Recomp/issues/29) ·
[Map tools](https://github.com/coreydwillis/DCoTE-mods/issues/82)

## Characters

The GOG levels hold 69 different character bodies under 41 names. A level loads only its own, so each map starts with
its own roster, and several maps already have two sides:

| Map | Bodies | Natural sides |
|---|---|---|
| `01_HOUSE` | 8 | Police and cultists |
| `02_STREETS_ONE_PT1` | 13 | Townspeople and hybrids |
| `04_JAIL_BREAK` | 10 | Prisoners and hybrids |
| `05_STREETS_THREE_PT2` | 13 | FBI agents and hybrids |
| `06_REFINERY_PT1` | 7 | FBI agents and hybrids |
| `07_ESOTERIC_ORDER_PT1` | 13 | Marines and the Order |
| `08_BOAT` | 7 | Sailors and Deep Ones |
| `10_AIR_FILLED_TUNNELS_PT1` | 8 | Hybrids and Deep Ones |

A larger roster on every map depends on
[loading characters from other levels](https://github.com/coreydwillis/DCoTE-mods/issues/38). All characters start with
equal stats. Small differences can come later as an option the host turns on. Each body still has to be tested as a
player, with its animations, weapons and hit areas. [Characters](https://github.com/coreydwillis/DCotE-Recomp/issues/24)

## Weapons

The exe has settings for the revolver, Colt 1911, shotgun, rifle, Thompson and the Deep One staff. Melee weapons come
on top. Arcade places them as pickups or gives everyone a set. In Escape from Innsmouth you bring them or find them,
and ammo is scarce.

## Known Limits

| Limit | Effect |
|---|---|
| A level holds 50 characters, and nothing stops more than 8 from being active | Players, bots and bodies may share the 50. Frame rate sets the real number |
| Each character has room for 8 attackers and 8 nearby threats | Extra ones are left out, so more than 8 can fight one target. Before the fix they overwrote memory. Not yet tried in a running game |
| One level part loads at a time | A match or raid stays in one part |
| `01_HOUSE`, `02_STREETS_ONE`, `06_REFINERY_EXPLOSION`, `06_REFINERY_PT5` and `09_REEF` have no combat positions | AI there goes straight for its target and takes no cover. Better for matches without bots |
| The game has one player, Jack | Other players' gear, wounds and sanity need their own state |

These come from reading the GOG 1.0(A) exe and game files. None has been tested in a multiplayer match.

## Order of Work

1. Two players move and see each other on one map.
2. Deathmatch for two, then more players, then Team Deathmatch.
3. Rounds, character choice and voting on a second map.
4. Bots, and the second set of arcade modes.
5. A raid with throwaway gear: exits, loot, wounds and AI enemies.
6. The stash, then dedicated servers and public raids.

Modes use their own names, rules text and art. Maps, characters, sounds and weapons always come from each player's own
copy of the game.
