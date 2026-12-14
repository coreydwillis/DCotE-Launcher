# Two-seat movement prototype

This Windows development fixture is designed to give two local game processes separate controls and a representation of the other seat in **01 House**. The prototype launcher provides **Host** and **Join**. The game hook requests the test map after the original menu initializes. The fixture omits the opening logos and intro videos.

## Prepare without launching

Run from the launcher checkout with the original GOG 1.0(A) installation, a Mod Studio CLI build, and a launcher game hook:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\multiplayer\prepare.ps1 `
    -Game "<GOG game folder>" -ModTool "<Mod Studio dist\dcotemod.exe>" -GameHook "<launcher out\obj\CoCHD.asi>"
powershell -NoProfile -ExecutionPolicy Bypass -File tools\multiplayer\lobby.ps1 -ValidateOnly
```

Preparation copies game data to `out\multiplayer-prototype` so it can change settings and rebuild the 01 House script bundle without touching the original game. Each seat has its own Documents folder and trace. The launcher installer and release packages do not include this experiment.

## Test by choice

Open `tools\multiplayer\Start-Prototype.cmd` in Explorer, or run the prototype lobby from PowerShell.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\multiplayer\lobby.ps1
```

Select **Host**, then **Join**. Both game processes should enter 01 House without a **New Game** click. Switch focus between the two windows and move each player in turn. Each window should update the remote proxy when it receives movement. Check `seat-1/movement.log` and `seat-2/movement.log` for the map request, proxy startup, and exchanged positions.

## Verified and pending

- The x86 hook and both prototype HFS scripts compile. Preparation verifies the original executable and stages two copies. `-ValidateOnly` checks both copies for fixture assets and leftover opening videos.
- Run two copies of the stand-alone `out/multiplayer-prototype/build/movement_test.exe` harness with arguments `1` and `2` concurrently. Each seat produces its own movement trajectory and verifies the exact positions received through Windows loopback UDP. The harness also checks that the adapter requests the test map once after menu initialization and leaves local input and normal teleports alone.
- The original game reached renderer initialization on a private desktop but did not reach the test map there. The visible in-game Host/Join, direct map entry, and movement checks are still pending. An earlier attempt using the game's Skip Menu option crashed during startup, so this fixture uses the original level-entry routine after menu initialization.
- This first adapter moves a scripted proxy. Animation and collision parity, session authority, map changes, respawns, remote Internet connections, and native Recomp integration are still open. [Runtime issue](https://github.com/coreydwillis/DCotE-Recomp/issues/18)

## Lessons from TES3MP

TES3MP separates the locally controlled player from the representation of a remote player. Its server forwards player positions to peers with the relevant cell loaded, while player cell changes and NPC state have separate messages. For DCoTE, that supports keeping the local controller and remote proxies separate, tagging updates with the current map and level generation when multiple maps are added, and giving each replicated actor a stable session ID. TES3MP can delegate a cell's AI actors to a client. The DCoTE plan keeps AI and competitive gameplay decisions on the host. [Local player](https://github.com/TES3MP/TES3MP/blob/0.8.1/apps/openmw/mwmp/LocalPlayer.cpp) · [Remote player position handling](https://github.com/TES3MP/TES3MP/blob/0.8.1/apps/openmw/mwmp/processors/player/ProcessorPlayerPosition.hpp) · [Server position routing](https://github.com/TES3MP/TES3MP/blob/0.8.1/apps/openmw-mp/processors/player/ProcessorPlayerPosition.hpp) · [Actor authority](https://docs.tes3mp.com/en/latest/api/ActorFunctions.html)
