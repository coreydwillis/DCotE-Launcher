#!/bin/sh
# Builds "Dark Corners of the Earth Launcher.app" (preview) for Apple silicon and Intel Macs.
#   ./build.sh          the app, in out/
#   ./build.sh --dmg    the app and a disk image to share it
# Needs Xcode 15 or later (or its command line tools). The app is signed ad hoc, not notarized.
set -eu
cd "$(dirname "$0")"
root=$(cd ../.. && pwd)
shared="$root/platforms/shared"

value() { sed -n "s/^  \"$1\": \"\(.*\)\",*$/\1/p" "$shared/product.json"; }
name=$(value name)
version=$(value version)
appid=$(value appId)

echo "== swift build ($version)"
swift build -c release --arch arm64 --arch x86_64
bin=$(swift build -c release --arch arm64 --arch x86_64 --show-bin-path)

app="out/$name.app"
rm -rf out
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$bin/DCoTELauncher" "$app/Contents/MacOS/"
cp -R "$shared" "$app/Contents/Resources/shared"
sed -e "s/@NAME@/$name/g" -e "s/@VERSION@/$version/g" -e "s/@APPID@/$appid/g" Info.plist.in > "$app/Contents/Info.plist"

echo "== icon"
set_dir=out/AppIcon.iconset
mkdir -p "$set_dir"
for s in 16 32 128 256 512; do
    sips -z $s $s "$root/assets/icon.png" --out "$set_dir/icon_${s}x${s}.png" > /dev/null
    sips -z $((s * 2)) $((s * 2)) "$root/assets/icon.png" --out "$set_dir/icon_${s}x${s}@2x.png" > /dev/null
done
iconutil -c icns "$set_dir" -o "$app/Contents/Resources/AppIcon.icns"
rm -rf "$set_dir"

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
