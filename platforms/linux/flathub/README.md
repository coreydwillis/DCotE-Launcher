# Publishing to Flathub and Bazaar

Bazaar (the default Flatpak software center on Bazzite and GNOME) reads its catalog and app cards directly from Flathub and each package's AppStream metadata. Once an app is published on Flathub, it appears in Bazaar automatically with its branding colors, screenshots, release notes, categories and input badges.

## Included Metadata and Config

- `../data/io.github.coreydwillis.DCoTELauncher.metainfo.xml`: AppStream metadata (branding colors, screenshots, description, developer, OARS content rating, links, categories, keywords, input support and release notes).
- `../data/io.github.coreydwillis.DCoTELauncher.desktop`: Freedesktop desktop entry.
- `io.github.coreydwillis.DCoTELauncher.yml`: Flathub `flatpak-builder` manifest.
- `flathub.json`: Limits Flathub builds to `x86_64`.

## Local Validation Before Submission

1. Update the release `url` and `sha256` in `io.github.coreydwillis.DCoTELauncher.yml` after publishing a GitHub release.
2. Validate the metadata and manifest using Flathub's official linter:

```sh
flatpak install -y flathub org.flatpak.Builder
flatpak run --command=flatpak-builder-lint org.flatpak.Builder appstream ../data/io.github.coreydwillis.DCoTELauncher.metainfo.xml
flatpak run --command=flatpak-builder-lint org.flatpak.Builder manifest io.github.coreydwillis.DCoTELauncher.yml
```

3. Test a local `flatpak-builder` build and lint the built repo:

```sh
flatpak run org.flatpak.Builder --force-clean --sandbox --user --install --install-deps-from=flathub --repo=repo builddir io.github.coreydwillis.DCoTELauncher.yml
flatpak run --command=flatpak-builder-lint org.flatpak.Builder repo repo
```

4. Submit a pull request to `https://github.com/flathub/flathub` (branch `new-pr`) containing `io.github.coreydwillis.DCoTELauncher.yml`, `flathub.json`, and the `.desktop` and `.metainfo.xml` files (or referencing them from the release archive).

## Flathub Review Notes

- **License:** `PolyForm-Noncommercial-1.0.0` is a non-FOSS license; Flathub accepts redistributable non-FOSS software when redistribution is permitted by the license and author.
- **Filesystem permissions:** `~/Games:create` and read-only access to GOG/Heroic/Bottles/Wine folders are used to detect and unpack the player's own copy of the game. Flathub reviewers may ask to narrow or justify broad paths during PR review (the launcher already supports the XDG FileChooser portal for arbitrary folders).
