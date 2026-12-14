# Mods

> Play mod packs with the launcher, and make your own with DCoTE Mod Studio.

## Play Mod Packs

The launcher's **Mods** page lists the mod packs in `<game>\mods\ModPacks`. Other tools, such as
[DCoTEHook](https://github.com/sucklead/DCoTEHook) by [sucklead](https://github.com/sucklead), use the same `mods` folder.

1. Select **Import** to add a pack from a `.zip` file.
2. Tick the packs you want.
3. Order them with **Move up** and **Move down**. Where two packs change the same thing, the lower one wins.
4. Select **Play**. The launcher applies the ticked packs to your copy of the game, then starts it.

Select a pack to see its author, version, description, credits, and changes. The details also say whether it needs a new
game, and whether its author used AI to make its art. If enabled packs include the same loose file or edit the same
setting, the details show the path and which pack takes precedence in the current load order. Move or untick a pack
to see the preview update before applying anything.

To add a pack by hand, select **Mods folder**, copy the pack in, and select **Refresh**.

To remove a pack's changes from the game, untick it and select **Play**.

Two built-in packs start disabled. Tick either one on the **Mods** page and select **Play**.

- **Fast as Fuck** sets five player movement speeds to 5× their original values, and the two jump speeds to 2×.
- **Snail Mail** halves movement speeds for 20 enemy profiles, including cultists, hybrids, Deep Ones, and polyps.
  Shared profiles such as generic humans and police keep their original speeds.

Untick a pack and select **Play** again to remove its changes. Other packs can override the same settings through load
order. Updates keep the packs you've added. Uninstalling the Windows launcher removes the two built-in packs,
unless you've edited them. The macOS and Linux launchers add them once, and don't bring back a pack you've deleted.

## How the Launcher and DCoTE Mod Studio Work Together

[DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods) is the mod maker for the game. It comes as an
app for Windows, macOS, and Linux, and a command-line tool, `dcotemod`.

| Step | Where | What happens |
|---|---|---|
| Make | DCoTE Mod Studio | You change scripts, levels, textures, sounds, text, or settings in a project |
| Test | DCoTE Mod Studio | **Run** (F5) builds and installs your changes into the `mods` folder and starts the game |
| Share | DCoTE Mod Studio | **Project > Export Mod Pack** writes a pack that holds your changes and none of the game's files |
| Play | The launcher | The player imports the pack on the **Mods** page and selects **Play** |

You don't need the Studio to play packs. When a pack changes level scripts, props, or text, the launcher uses its own
copy of `dcotemod` to rebuild those files from your copy of the game.

Mods never change the game's own files. The game reads the files in `<game>\mods` in place of the originals. See
[Technical Notes](technical-notes.md#mods-folder).

## Make Your Own Mods

Start with DCoTE Mod Studio's documentation:

| To | See |
|---|---|
| Make a first mod | [Getting Started](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/getting-started.md) |
| Learn how mods reach the game | [How Mods Reach the Game](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/getting-started.md#how-mods-reach-the-game) |
| Share your mod as a pack | [Mod Packs](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/mod-packs.md) |

## Mod Pack Safety

A mod pack holds data only: scripts, settings, text, and media. The launcher refuses programs, and files that point
outside the pack.

## Related

- [Using the Launcher](launcher.md)
- [Troubleshooting](troubleshooting.md#mod-packs)
