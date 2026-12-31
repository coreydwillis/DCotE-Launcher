#!/bin/sh
# Makes the download for SteamOS, Bazzite and other systems with Flatpak: out/DCoTE_Launcher_<version>_SteamOS_Bazzite.flatpak.
# It has what build.sh made, so run that first. GTK, libadwaita and Python come from the GNOME runtime on Flathub, which
# Flatpak gets by itself. Needs flatpak and appstreamcli with compose (Ubuntu: sudo apt install flatpak appstream appstream-compose librsvg2-bin librsvg2-common).
set -eu
cd "$(dirname "$0")"
id=io.github.coreydwillis.DCoTELauncher
runtime=50
source=out/DCoTE_Launcher
[ -d "$source/helpers" ] || { echo "Run build.sh first." >&2; exit 1; }
version=$(sed -n 's/^ *"version": "\(.*\)",*$/\1/p' ../shared/product.json)
grep -q "<release version=\"$version\"" "data/$id.metainfo.xml" || { echo "$version isn't in the metainfo file." >&2; exit 1; }

work=out/flatpak app=out/flatpak/app files=out/flatpak/app/files
rm -rf "$work"
mkdir -p "$files" "$app/var"
# what flatpak build-init writes, which asks for the whole GNOME SDK. Nothing is compiled here
printf '[Application]\nname=%s\nruntime=org.gnome.Platform/x86_64/%s\nsdk=org.gnome.Sdk/x86_64/%s\n' "$id" "$runtime" "$runtime" > "$app/metadata"

lib=$files/share/dcote-launcher
mkdir -p "$lib" "$files/bin" "$files/share/applications" "$files/share/metainfo" "$files/share/licenses/$id"
cp -R "$source/dcote_launcher" "$source/dcote-launcher" "$source/helpers" "$lib/"
ln -s ../share/dcote-launcher/dcote-launcher "$files/bin/dcote-launcher"
cp "$source/LICENSE" "$files/share/licenses/$id/"
cp "data/$id.desktop" "$files/share/applications/"
cp "data/$id.metainfo.xml" "$files/share/metainfo/"
if command -v desktop-file-validate >/dev/null 2>&1; then
    desktop-file-validate "$files/share/applications/$id.desktop"
fi
appstreamcli validate --no-net --explain "$files/share/metainfo/$id.metainfo.xml"
mkdir -p "$files/share/icons/hicolor/scalable/apps" "$files/share/icons/hicolor/128x128/apps" "$files/share/icons/hicolor/512x512/apps"
cp "$source/data/icon.svg" "$files/share/icons/hicolor/scalable/apps/$id.svg"
rsvg-convert -w 128 -h 128 "$source/data/icon.svg" -o "$files/share/icons/hicolor/128x128/apps/$id.png"
rsvg-convert -w 512 -h 512 "$source/data/icon.svg" -o "$files/share/icons/hicolor/512x512/apps/$id.png"
# the name, icon and version that an app store shows
appstreamcli compose --print-report=full --prefix=/ --origin="$id" --result-root="$files" --data-dir="$files/share/app-info/xmls" \
    --icons-dir="$files/share/app-info/icons/flatpak" --components="$id" "$files"

# Only what the launcher needs. A game in another folder is opened with the file chooser, which gives access to that folder.
#   X11           only on a desktop without Wayland, and in SteamOS's Gaming Mode
#   ~/Games       where GOG's installer is unpacked, and where Heroic and Lutris keep games
#   the others    the list of Heroic's games, the folders of Bottles and Wine, and GOG's installer in Downloads
flatpak build-finish "$app" --command=dcote-launcher \
    --socket=wayland --socket=fallback-x11 --share=ipc --socket=pulseaudio --device=dri --share=network \
    --filesystem=~/Games:create --filesystem=xdg-download:ro \
    --filesystem=xdg-config/heroic/gog_store:ro --filesystem=~/.var/app/com.heroicgameslauncher.hgl/config/heroic/gog_store:ro \
    --filesystem=~/.var/app/com.usebottles.bottles/data/bottles/bottles --filesystem=~/.wine/drive_c
# controllers. Flatpak 1.16 knows "input", but the version that builds this may not. An older one ignores it
sed -i 's/^devices=dri;$/devices=dri;input;/' "$app/metadata"
grep -q '^devices=dri;input;$' "$app/metadata"
# Avoid archive-z2 zlib compression on the temporary repo (especially the ~150 MB bundled clang binary)
# since build-bundle immediately reads it back to compress the final single-file bundle.
if command -v ostree >/dev/null 2>&1; then
    mkdir -p "$work/repo"
    ostree --repo="$work/repo" init --mode=bare-user-only
fi
flatpak build-export --no-update-summary "$work/repo" "$app" stable
if [ "${1:-}" = "--repo-only" ]; then
    flatpak build-update-repo "$work/repo"
    exit 0
fi
flatpak build-bundle "$work/repo" "out/DCoTE_Launcher_${version}_SteamOS_Bazzite.flatpak" "$id" stable \
    --runtime-repo=https://dl.flathub.org/repo/flathub.flatpakrepo
rm -rf "$work"
ls -lh out/*.flatpak
