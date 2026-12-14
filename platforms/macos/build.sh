#!/bin/sh
# Builds "Dark Corners of the Earth Launcher.app" for Apple silicon Macs with macOS 26 or later.
#   ./build.sh          the app, in out/
#   ./build.sh --dmg    the app and a disk image to share it
# Needs Xcode 26 or later, and what helpers.sh needs. The app is signed ad hoc, not notarized.
set -eu
cd "$(dirname "$0")"
root=$(cd ../.. && pwd)
shared="$root/platforms/shared"

value() { sed -n "s/^  \"$1\": \"\(.*\)\",*$/\1/p" "$shared/product.json"; }
name=$(value name)
version=$(value version)
appid=$(value appId)

./helpers.sh

echo "== swift build ($version)"
swift build -c release --arch arm64
bin=$(swift build -c release --arch arm64 --show-bin-path)

app="out/$name.app"
rm -rf out
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$bin/DCoTELauncher" "$app/Contents/MacOS/"
cp -R "$shared" "$app/Contents/Resources/shared"
mkdir -p "$app/Contents/Resources/shared/multiplayer"
cp -R "$root/tools/multiplayer/launch-native.sh" "$root/tools/multiplayer/scripts" "$app/Contents/Resources/shared/multiplayer/"
cp -R "$root/payload/mods/ModPacks" "$app/Contents/Resources/shared/"
sed -e "s/@NAME@/$name/g" -e "s/@VERSION@/$version/g" -e "s/@APPID@/$appid/g" Info.plist.in > "$app/Contents/Info.plist"

echo "== icon"
xcrun actool AppIcon.icon --compile "$app/Contents/Resources" --app-icon AppIcon --platform macosx --target-device mac \
    --minimum-deployment-target 26.0 --output-partial-info-plist out/icon.plist --errors --warnings
test -f "$app/Contents/Resources/Assets.car"
rm -f out/icon.plist

mkdir "$app/Contents/Helpers"
cp helpers/innoextract "$app/Contents/Helpers/"
cp -R helpers/dcotemod "$app/Contents/Resources/dcotemod"
cp -R helpers/licenses "$app/Contents/Resources/licenses"
[ ! -d "helpers/DCoTE Recomp.app" ] || ditto "helpers/DCoTE Recomp.app" "$app/Contents/Helpers/DCoTE Recomp.app"

# from the inside out; DCoTE Recomp is signed already
codesign --force --sign - "$app/Contents/Helpers/innoextract"
find "$app/Contents/Resources/dcotemod" -name '*.dylib' -exec codesign --force --sign - {} +
codesign --force --sign - "$app/Contents/Resources/dcotemod/dcotemod"
codesign --force --sign - "$app"
codesign --verify --deep --strict "$app"
echo "== $app"

if [ "${1:-}" = "--dmg" ]; then
    stage=out/dmg
    mkdir -p "$stage"
    cp -R "$app" "$stage/"
    ln -s /Applications "$stage/Applications"
    dmg="out/DCoTE_Launcher_${version}_macOS.dmg"
    # hdiutil's own guess of the size is too small
    size=$(( $(du -sm "$stage" | cut -f1) + 200 ))
    hdiutil create -volname "$name" -srcfolder "$stage" -size "${size}m" -ov -format UDZO "$dmg" > /dev/null
    rm -rf "$stage"
    echo "== $dmg"
fi
