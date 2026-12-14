#!/bin/sh
# Builds "Dark Corners of the Earth Launcher.app" (preview) for Apple silicon Macs with macOS 26 or later.
#   ./build.sh          the app, in out/
#   ./build.sh --dmg    the app and a disk image to share it
# Needs Xcode 26 or later. The app is signed ad hoc, not notarized.
set -eu
cd "$(dirname "$0")"
root=$(cd ../.. && pwd)
shared="$root/platforms/shared"

value() { sed -n "s/^  \"$1\": \"\(.*\)\",*$/\1/p" "$shared/product.json"; }
name=$(value name)
version=$(value version)
appid=$(value appId)

echo "== swift build ($version)"
swift build -c release --arch arm64
bin=$(swift build -c release --arch arm64 --show-bin-path)

app="out/$name.app"
rm -rf out
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$bin/DCoTELauncher" "$app/Contents/MacOS/"
cp -R "$shared" "$app/Contents/Resources/shared"
sed -e "s/@NAME@/$name/g" -e "s/@VERSION@/$version/g" -e "s/@APPID@/$appid/g" Info.plist.in > "$app/Contents/Info.plist"

echo "== icon"
xcrun actool AppIcon.icon --compile "$app/Contents/Resources" --app-icon AppIcon --platform macosx --target-device mac \
    --minimum-deployment-target 26.0 --output-partial-info-plist out/icon.plist --errors --warnings
test -f "$app/Contents/Resources/Assets.car"
rm -f out/icon.plist

codesign --force --deep --sign - "$app"
echo "== $app"

if [ "${1:-}" = "--dmg" ]; then
    stage=out/dmg
    mkdir -p "$stage"
    cp -R "$app" "$stage/"
    ln -s /Applications "$stage/Applications"
    dmg="out/DCoTE_Launcher_${version}_macOS_preview.dmg"
    hdiutil create -volname "$name" -srcfolder "$stage" -ov -format UDZO "$dmg" > /dev/null
    rm -rf "$stage"
    echo "== $dmg"
fi
