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
mkdir -p "$files/share/icons/hicolor/scalable/apps" "$files/share/icons/hicolor/128x128/apps"
cp "$source/data/icon.svg" "$files/share/icons/hicolor/scalable/apps/$id.svg"
rsvg-convert -w 128 -h 128 "$source/data/icon.svg" -o "$files/share/icons/hicolor/128x128/apps/$id.png"
# the name, icon and version that an app store shows
appstreamcli compose --print-report=full --prefix=/ --origin="$id" --result-root="$files" --data-dir="$files/share/app-info/xmls" \
    --icons-dir="$files/share/app-info/icons/flatpak" --components="$id" "$files"

# The game can be on any drive, and mod packs change files in its folder. Other apps' folders are closed unless named.
# all devices: the graphics card and controllers
flatpak build-finish "$app" --command=dcote-launcher \
    --socket=wayland --socket=x11 --share=ipc --socket=pulseaudio --device=all --share=network \
    --filesystem=home --filesystem=/run/media --filesystem=/media --filesystem=/mnt --filesystem=/var/mnt \
    --filesystem=~/.var/app/com.heroicgameslauncher.hgl --filesystem=~/.var/app/com.usebottles.bottles \
    --filesystem=~/.var/app/com.valvesoftware.Steam
flatpak build-export "$work/repo" "$app" stable
flatpak build-bundle "$work/repo" "out/DCoTE_Launcher_${version}_SteamOS_Bazzite.flatpak" "$id" stable \
    --runtime-repo=https://dl.flathub.org/repo/flathub.flatpakrepo
rm -rf "$work"
ls -lh out/*.flatpak
