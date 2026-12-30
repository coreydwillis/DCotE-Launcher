# DCoTE Launcher

Cross-platform launcher, mod pack support, and PsyNet online multiplayer for *Call of Cthulhu: Dark Corners of the Earth* on **Windows**, **macOS**, and **Linux / SteamOS**.

Licensed under the **[MIT License](LICENSE)**.

> **Clean-room standalone repository:** Rebuilt from scratch as a standalone, non-fork MIT-licensed repository. Zero legacy upstream fork code or history is included.

## Status
- **macOS (`platforms/macos/`):** Complete SwiftUI launcher + `DCotE-Recomp` (`1.6.0-38`) integration + PsyNet `v2.8.0` multiplayer.
- **Linux / SteamOS (`platforms/linux/`):** Complete GTK launcher + `DCotE-Recomp` (`1.6.0-38`) integration + PsyNet `v2.8.0` multiplayer.
- **Shared Multiplayer (`src/multiplayer/`):** `mp_net.h`, `mp_game.h`, and `libhydrogen` (ISC) with PsyNet `v2.8.0` join proof tokens (`PSY2Q`), `host_secret`, and LAN beacons.
- **Windows clean-room rewrite (in progress):**
  - Done in this seed: `src/app.manifest`, `src/launcher/AssemblyInfo.cs`, `src/setup/AssemblyInfo.cs`, `src/asi/cochd.rc`, `payload/Engine/scripts/CoCHD.ini`, `src/common/Theme.cs`, `src/common/IniDoc.cs`, plus all existing custom pages (`MultiplayerPage.cs`, `ModsPage.cs`, `AccessibilityPage.cs`, etc.) and custom ASI headers (`src/asi/*.h`).
  - Remaining to rewrite cleanly from scratch (leaning on MIT `cerwym/CoCFix`):
    - Phase 2: `src/common/Game.cs`, `GameOptions.cs`, `PatchSettings.cs`, `Native.cs`, `Text.cs`, `src/setup/Program.cs`, `Installer.cs`, `SetupForm.cs`
    - Phase 3: `src/launcher/Program.cs`, `Pad.cs`, `LauncherForm.cs`
    - Phase 4: `src/asi/sony_pad.h`, `src/asi/cochd.c` (with `/GS` enabled and safe bounded string handling)

See [CREDITS.md](CREDITS.md) and [THIRD-PARTY.txt](THIRD-PARTY.txt) for licenses and credits.
