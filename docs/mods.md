# Mods

> Play mod packs with the launcher, and make your own with DCoTE Mod Studio.

## Play mod packs

The launcher's **Mods** page lists the mod packs in `<game>\mods\ModPacks`. That is the same `mods` folder that
DCoTEHook and Vortex use.

1. Select **Import** to add a pack someone shared as a `.zip`.
2. Tick the packs you want.
3. Order them with **Move up** and **Move down**. Where two packs change the same thing, the lower one wins.
4. Select **Play**. The launcher applies the ticked packs to your copy of the game, then starts it.

Select a pack to see its details: author, version, description, credits, tags, the list of changes, whether it needs a
new game, and whether its author says AI was used to make its art. **Mods folder** opens the folder, and **Refresh**
reads it again after you add a pack by hand.

Each pack shows its logo when it has one. A logo must be a PNG or JPEG of at most 512 KB, from 64 to 512 pixels on a
side, and square or nearly square. A missing or broken logo shows a puzzle piece instead.

Untick a pack and select **Play** to remove its changes from the game.

### Built-in packs

Five packs come with the launcher:

| Pack | What it does |
|---|---|
| **All Weapons** | Every level starts with all the weapons and ammunition |
| **God Mode** | Jack can't be hurt |
| **Double Ammo Capacity** | Jack carries twice as much ammunition for every gun |
| **Unlock Difficulties and Cinematics** | Unlocks every difficulty level and the cinematics |
| **Developer Debug Menu** | Turns on the game's debug menu setting. Experimental: how to open the menu is still being worked out |

## How the launcher and DCoTE Mod Studio work together

[DCoTE Mod Studio](https://github.com/coreydwillis/DCoTE-mods) is the mod maker for the game. It comes as two
programs: the Studio, a Windows app, and `dcotemod`, the command-line tool that does the work.

| Step | Where | What happens |
|---|---|---|
| Make | DCoTE Mod Studio | You change scripts, levels, textures, sounds, text or settings in a project |
| Test | DCoTE Mod Studio | **Run** (F5) builds and installs your changes into the `mods` folder and starts the game |
| Share | DCoTE Mod Studio | **Project > Export Mod Pack** writes a pack that holds your changes and none of the game's files |
| Play | The launcher | The player imports the pack on the **Mods** page and selects **Play** |

The setup installs `dcotemod.exe` into `_HDPatch\DCoTE-mods`. When a pack changes level scripts, props or text inside
the game's packed files, the launcher runs it to rebuild those files from the player's own copy of the game. Players
don't need to install the Studio to play packs.

The launcher's `CoCHD.asi` makes the game read files from `<game>\mods\` in place of the originals, and writes each
`mods\Settings\<name>.xml` over the matching settings built into the exe. Both work without changing the game's own
files. See [Technical notes](technical-notes.md#mods-folder).

## Make your own mods

Start with DCoTE Mod Studio's documentation:

| To | See |
|---|---|
| Make a first mod | [Getting started](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/getting-started.md) |
| Learn how mods reach the game | [How mods reach the game](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/getting-started.md#how-mods-reach-the-game) |
| Share your mod as a pack | [Mod packs](https://github.com/coreydwillis/DCoTE-mods/blob/main/docs/mod-packs.md) |

**About** and **Mods > Get DCoTE Mod Studio** in the launcher open the Studio's page.

## Mod pack safety

The launcher refuses packs whose files point outside the pack, and packs that contain programs. A pack holds data
only: changed scripts, settings, text and media. A pack's logo is read only from a picture inside the pack, and the
launcher checks the picture before it shows it.

## Related

- [Using the launcher](launcher.md)
- [Troubleshooting](troubleshooting.md#mods)
