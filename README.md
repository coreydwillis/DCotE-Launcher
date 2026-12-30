<div align="center">

<img src="assets/icon.svg" alt="DCoTE Launcher" width="96" height="96">

# Dark Corners of the Earth Launcher

Cross-platform launcher, mod pack manager, and **PsyNet online multiplayer** for *Call of Cthulhu: Dark Corners of the Earth* on **Windows**, **macOS**, and **Linux / SteamOS**.

[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![Release](https://img.shields.io/github/v/release/coreydwillis/DCotE-Launcher)](https://github.com/coreydwillis/DCotE-Launcher/releases/latest)
[![Documentation](https://img.shields.io/badge/docs-GitHub%20Pages-informational)](https://coreydwillis.github.io/DCotE-Launcher/)

<br>

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/images/launcher-display-light.png">
  <img src="docs/images/launcher-display-dark.png" alt="DCoTE Launcher display settings" width="760">
</picture>

</div>

---

## Features

- **Cross-platform:** Native SwiftUI launcher on **macOS** (Apple silicon), GTK/Adwaita launcher on **Linux & SteamOS / Bazzite** (Flatpak and tarball), and Windows 10/11 support (clean-room MIT rewrite tracked in [`#1`](https://github.com/coreydwillis/DCotE-Launcher/issues/1)).
- **Online Multiplayer (PsyNet `v2.8.0`):** Host or join public/private rooms with room codes, auto-updating Public Games lobby list, `PSY2Q` join proof verification, LAN discovery beacons, and no port forwarding required.
- **Mod Packs & DCoTE Mod Studio:** Install, enable, reorder, and check overlaps for mod packs built with [DCoTE-mods](https://github.com/coreydwillis/DCoTE-mods).
- **Accessibility & Enhancements:** Subtitle color/size/background, screen shake/flash/distortion controls, modern mouse look, controller support, Xbox lighting, and optional quality-of-life tweaks.
- **Clean-room MIT repository:** Standalone non-fork repository under the **[MIT License](LICENSE)** using only verified MIT/BSD/ISC third-party components.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/images/launcher-mods-light.png">
    <img src="docs/images/launcher-mods-dark.png" alt="DCoTE Launcher mods tab" width="49%">
  </picture>
  <picture>
    <source media="(prefers-color-scheme: light)" srcset="docs/images/launcher-accessibility-light.png">
    <img src="docs/images/launcher-accessibility-dark.png" alt="DCoTE Launcher accessibility tab" width="49%">
  </picture>
</p>

## Downloads & Getting Started

Grab the latest build from **[Releases](https://github.com/coreydwillis/DCotE-Launcher/releases/latest)** and supply your own legal copy of *Call of Cthulhu: Dark Corners of the Earth* (no game files are included):

- **macOS (Apple silicon):** `DCoTE_Launcher_<version>_macOS.dmg` — uses [DCotE-Recomp](https://github.com/coreydwillis/DCotE-Recomp)
- **Linux:** `DCoTE_Launcher_<version>_Linux.tar.xz` — uses [DCotE-Recomp](https://github.com/coreydwillis/DCotE-Recomp) with SDL 3 + DXVK
- **SteamOS / Bazzite:** `DCoTE_Launcher_<version>_SteamOS_Bazzite.flatpak`
- **Windows:** Clean-room MIT rewrite of the remaining Windows game hook/setup/shell files is tracked in **[`#1`](https://github.com/coreydwillis/DCotE-Launcher/issues/1)**.

## Documentation

- **[Documentation Site](https://coreydwillis.github.io/DCotE-Launcher/)**
- **[Multiplayer Guide](docs/multiplayer.md)**
- **[macOS & Linux Setup](platforms/README.md)**
- **[Mod Packs & DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods)**
- **[Credits & Licenses](CREDITS.md)** · **[Third-Party Notices](THIRD-PARTY.txt)**

## Related Projects

- **[DCotE-Recomp](https://github.com/coreydwillis/DCotE-Recomp)** — native macOS (Metal) & Linux (SDL 3 / DXVK) game runtime bundled by this launcher
- **[DCoTE-mods](https://github.com/coreydwillis/DCoTE-mods)** — DCoTE Mod Studio editor and `dcotemod` CLI
- **[psynet-server](https://github.com/coreydwillis/psynet-server)** — shared lobby directory and UDP relay server for online multiplayer

---

<small>*Call of Cthulhu: Dark Corners of the Earth* © 2005 Bethesda Softworks LLC, a ZeniMax Media company. Developed by Headfirst Productions. *Call of Cthulhu* is a registered trademark of Chaosium Inc. This launcher is an unofficial fan project and contains no game files.</small>
