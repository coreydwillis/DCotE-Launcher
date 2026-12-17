---
title: Home
description: "Play Call of Cthulhu: Dark Corners of the Earth on Windows, macOS, and Linux (including Bazzite and SteamOS) with 4K widescreen, controllers, bug fixes, and one-click mod packs."
---

<div class="hero">
  <div class="hero-header">
    <img class="hero-icon" src="{{ '/assets/icon.svg' | relative_url }}" alt="Dark Corners of the Earth Launcher icon">
    <div>
      <span class="hero-badge">Windows 10/11 / macOS 26 / Linux (Bazzite &amp; SteamOS)</span>
      <h1>Dark Corners of the Earth Launcher</h1>
    </div>
  </div>
  <p class="hero-lead">
    Modern launcher for <em>Call of Cthulhu: Dark Corners of the Earth</em> (2005). Replaces the original launcher with native 4K and widescreen support, safe Alt+Tab, controller mapping, bug fixes, and one-click mod packs. No game files are included.
  </p>
  <div class="hero-actions">
    <a class="btn btn-primary" href="{{ site.releases_url }}" target="_blank" rel="noopener">Download Latest Release</a>
    <a class="btn btn-secondary" href="{{ '/docs/getting-started.html' | relative_url }}">Getting Started</a>
    <a class="btn btn-secondary" href="{{ '/platforms/' | relative_url }}">Linux &amp; macOS Setup</a>
  </div>
  <div class="hero-shot">
    <img class="theme-img-dark" src="{{ '/docs/images/launcher-game-dark.png' | relative_url }}" alt="Dark Corners of the Earth Launcher main window (dark theme)">
    <img class="theme-img-light" src="{{ '/docs/images/launcher-game-light.png' | relative_url }}" alt="Dark Corners of the Earth Launcher main window (light theme)">
  </div>
</div>

## Install by Platform

<div class="card-grid">
  <a class="card" href="{{ '/docs/getting-started.html' | relative_url }}">
    <h3>Windows 10 &amp; 11</h3>
    <p>Download <code>DCoTE_Launcher_&lt;version&gt;_Windows_Setup.exe</code>, run it, and select Install. Works with GOG and Steam releases.</p>
  </a>
  <a class="card" href="{{ '/platforms/#install-on-steamos-or-bazzite' | relative_url }}">
    <h3>Linux (Bazzite, SteamOS &amp; Distros)</h3>
    <p>Runs the GOG release natively without Wine via <code>DCotE-Recomp</code> (Vulkan 1.3). Available as a Flatpak for Bazzite/SteamOS and a <code>.tar.xz</code> archive.</p>
  </a>
  <a class="card" href="{{ '/platforms/' | relative_url }}">
    <h3>macOS (Apple Silicon)</h3>
    <p>Runs natively on macOS 26+ with no Windows or Wine. Drop the GOG offline backup installer onto the app window and click Play.</p>
  </a>
</div>

## Screenshots

<div class="shot-grid">
  <figure class="shot-card">
    <img class="theme-img-dark" src="{{ '/docs/images/launcher-display-dark.png' | relative_url }}" alt="Display settings (dark theme)">
    <img class="theme-img-light" src="{{ '/docs/images/launcher-display-light.png' | relative_url }}" alt="Display settings (light theme)">
    <figcaption>Native resolution, widescreen 4:3 HUD centering, FOV, and 30 to 240 FPS caps.</figcaption>
  </figure>
  <figure class="shot-card">
    <img class="theme-img-dark" src="{{ '/docs/images/launcher-mods-dark.png' | relative_url }}" alt="Mods page (dark theme)">
    <img class="theme-img-light" src="{{ '/docs/images/launcher-mods-light.png' | relative_url }}" alt="Mods page (light theme)">
    <figcaption>One-click mod pack management for packs built with DCoTE Mod Studio.</figcaption>
  </figure>
  <figure class="shot-card">
    <img class="theme-img-dark" src="{{ '/docs/images/launcher-controller-dark.png' | relative_url }}" alt="Controller layout (dark theme)">
    <img class="theme-img-light" src="{{ '/docs/images/launcher-controller-light.png' | relative_url }}" alt="Controller layout (light theme)">
    <figcaption>Xbox, DualShock 4, and DualSense support with modern layouts.</figcaption>
  </figure>
  <figure class="shot-card">
    <img class="theme-img-dark" src="{{ '/docs/images/setup-dark.png' | relative_url }}" alt="Setup window (dark theme)">
    <img class="theme-img-light" src="{{ '/docs/images/setup-light.png' | relative_url }}" alt="Setup window (light theme)">
    <figcaption>Guided installer and clean uninstall that restores original game files.</figcaption>
  </figure>
</div>

## Documentation

<div class="card-grid">
  <a class="card" href="{{ '/docs/launcher.html' | relative_url }}">
    <h3>Using the Launcher</h3>
    <p>Full guide to Display, Graphics, ReShade, Audio, Key Bindings, Cheats, and Bodies After Death.</p>
  </a>
  <a class="card" href="{{ '/docs/mods.html' | relative_url }}">
    <h3>Mod Packs</h3>
    <p>Install, enable, and create mod packs using DCoTE Mod Studio.</p>
  </a>
  <a class="card" href="{{ '/docs/fixes/' | relative_url }}">
    <h3>Fix Guides</h3>
    <p>Technical breakdowns of each gameplay, display, lighting, and stability fix.</p>
  </a>
  <a class="card" href="{{ '/docs/troubleshooting.html' | relative_url }}">
    <h3>Troubleshooting</h3>
    <p>Known issues, log locations, and how to report a bug.</p>
  </a>
</div>
