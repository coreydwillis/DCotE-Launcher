#!/bin/sh
# Builds the download: out/DCoTE_Launcher_<version>_Linux.tar.xz, with the programs of helpers.sh in it.
set -eu
cd "$(dirname "$0")"
root=$(cd ../.. && pwd)
./helpers.sh
version=$(sed -n 's/^ *"version": "\(.*\)",*$/\1/p' ../shared/product.json)
name=DCoTE_Launcher
rm -rf out
mkdir -p "out/$name"
cp -R dcote_launcher data install.sh dcote-launcher "$root/LICENSE" "out/$name/"
mkdir -p "out/$name/helpers"
cp -R helpers/DCoTE_Recomp helpers/dcotemod helpers/innoextract helpers/licenses "out/$name/helpers/"
cp "$root/assets/icon.svg" "out/$name/data/"
find "out/$name" -name __pycache__ -type d -prune -exec rm -rf {} +
mkdir -p "out/$name/dcote_launcher/data"
cp -R ../shared "out/$name/dcote_launcher/data/shared"
mkdir -p "out/$name/dcote_launcher/data/shared/multiplayer"
cp -R "$root/tools/multiplayer/launch-native.sh" "$root/tools/multiplayer/scripts" "out/$name/dcote_launcher/data/shared/multiplayer/"
cp -R "$root/payload/mods/ModPacks" "out/$name/dcote_launcher/data/shared/"
tar -C out -cf - "$name" | xz -T0 -6 > "out/${name}_${version}_Linux.tar.xz"
ls -lh out/*.tar.xz
