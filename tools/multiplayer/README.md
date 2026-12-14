# Two-seat LAN movement preview

Use the same preview and the GOG 1.0(A) version of the game on two computers connected to the same local network. Windows runs the game through the Windows hook. Apple-silicon macOS and x86-64 Linux use the bundled native Recomp adapter.

1. Open **Multiplayer** on macOS or Linux, or **Game → Open Multiplayer** on Windows.
2. On the first computer, note the session code and local IPv4 address, then select **Host**.
3. On the second computer, enter that address and the same session code, then select **Join**.
4. Both games should skip the opening videos and enter **01 House**. Move each player and check whether the other window shows the remote character moving.

The preview uses UDP port 39741 on the host. Windows may prompt to allow the game on the private network. The code identifies this test session on the LAN. Each launch uses a separate game profile. For troubleshooting, look for `movement.log` in `%LOCALAPPDATA%\DCoTE Launcher\Multiplayer` on Windows, `~/Library/Application Support/DCoTE Recomp/multiplayer` on macOS, or `~/.local/share/dcote-recomp/multiplayer` on Linux. Flatpak uses its own data folder under `~/.var/app/io.github.coreydwillis.DCoTELauncher/data`.

## Prepare the Windows developer fixture

Run from the launcher checkout with the original GOG 1.0(A) installation, a Mod Studio CLI build, and a launcher game hook:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\multiplayer\prepare.ps1 `
    -Game "<GOG game folder>" -ModTool "<Mod Studio dist\dcotemod.exe>" -GameHook "<launcher out\obj\CoCHD.asi>"
powershell -NoProfile -ExecutionPolicy Bypass -File tools\multiplayer\lobby.ps1 -ValidateOnly
```

Preparation copies game data to `out\multiplayer-prototype` so it can change settings and rebuild the 01 House script bundle. Each seat has its own Documents folder and trace.

## Test by choice

Open `tools\multiplayer\Start-Prototype.cmd` in Explorer, or run the prototype lobby from PowerShell.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\multiplayer\lobby.ps1
```

Select **Host**, then **Join**. Both game processes should enter 01 House without a **New Game** click. Switch focus between the two windows and move each player in turn. Each window should update the remote proxy when it receives movement. Check `seat-1/movement.log` and `seat-2/movement.log` for the map request, proxy startup, and exchanged positions.

## Verified and pending

- The x86 hook and both prototype HFS scripts compile. Preparation verifies the original executable and stages two copies. `-ValidateOnly` checks both copies for fixture assets and leftover opening videos.
- Run two copies of the stand-alone `out/multiplayer-prototype/build/movement_test.exe` harness with arguments `1` and `2` concurrently. The harness verifies independent positions in both directions over loopback or the host's LAN interface and checks that the adapter requests the test map once after menu initialization. It also checks that the adapter leaves local input and normal teleports alone.
- The Windows game reached renderer initialization on a private desktop. Visible in-game entry and movement across physical computers are pending. Both runtime adapters request the test map through the game's level-entry routine after menu initialization.
- The preview moves a scripted proxy. Animation and collision parity, host-owned gameplay, combat, map votes, full matches, and online play remain future work. [Runtime issue](https://github.com/coreydwillis/DCotE-Recomp/issues/18)

## Lessons from TES3MP

TES3MP separates the locally controlled player from the representation of a remote player. Its server forwards player positions to peers with the relevant cell loaded, while player cell changes and NPC state have separate messages. For DCoTE, that supports keeping the local controller and remote proxies separate, tagging updates with the current map and level generation when multiple maps are added, and giving each replicated actor a stable session ID. TES3MP can delegate a cell's AI actors to a client. The DCoTE plan keeps AI and competitive gameplay decisions on the host. [Local player](https://github.com/TES3MP/TES3MP/blob/0.8.1/apps/openmw/mwmp/LocalPlayer.cpp) · [Remote player position handling](https://github.com/TES3MP/TES3MP/blob/0.8.1/apps/openmw/mwmp/processors/player/ProcessorPlayerPosition.hpp) · [Server position routing](https://github.com/TES3MP/TES3MP/blob/0.8.1/apps/openmw-mp/processors/player/ProcessorPlayerPosition.hpp) · [Actor authority](https://docs.tes3mp.com/en/latest/api/ActorFunctions.html)
