# Psylaunch Preview Add-on (Windows First)

This directory is an isolated, side-by-side **Windows preview add-on** for testing
[Psylaunch](https://github.com/coreydwillis/Psylaunch) against Dark Corners of the Earth Launcher
without changing existing releases, installers, or user settings.

## Safety guarantees

- Uses a separate app ID (`io.github.coreydwillis.DCoTELauncher.Preview`) and product ID
  (`dcote-launcher-preview`).
- Disables the auto-updater (`capabilities.updater.enabled: false`) so preview builds never
  overwrite a regular release install.
- Omits `product.uriScheme` so it does not hijack existing URI scheme registrations.
- Ships as a portable `.zip` via a manual (`workflow_dispatch`) Windows-only workflow:
  `.github/workflows/psylaunch-windows-preview.yml`.
- Leaves `src/launcher/`, `platforms/`, and `.github/workflows/release.yml` untouched.

## Rollout plan

1. Validate this Windows-only portable preview build end-to-end (UI layout, controller diagram,
   `CoCMainWin32.exe` detection, hosting options including `coop_slot`, and problem reporting).
2. Expand the adapter to full `CoCHD.ini` / mod pack / player-added download support.
3. Add macOS and Linux preview builds and enable the Gate 5 consumer canary in Psylaunch.
4. Plan final cutover with exact existing asset names (`DCoTE_Launcher_<ver>_*`) and config migration.

Tracking issue: https://github.com/coreydwillis/Psylaunch/issues/15
