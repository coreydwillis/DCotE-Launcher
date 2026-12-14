#!/bin/sh
# Start the native LAN movement preview using the game's original files and a private profile.
set -eu

role=$1
address=$2
code=$3
game=$4
modtool=$5
runtime=$6
preview_home=$7
here=$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)

case "$role" in
    host) seat=1 ;;
    join) seat=2 ;;
    *) echo "Choose Host or Join." >&2; exit 2 ;;
esac
case "$code" in
    ????????) ;;
    *) echo "Enter an eight-digit hexadecimal session code." >&2; exit 2 ;;
esac
case "$code" in
    00000000|*[!0-9a-fA-F]*) echo "Enter a nonzero hexadecimal session code." >&2; exit 2 ;;
esac

mkdir -p "$preview_home"
work=$(mktemp -d "$preview_home/01-House.XXXXXX")
printf 'Multiplayer log: %s\n' "$work/movement.log"
exec >>"$work/movement.log" 2>&1
mkdir "$work/bin" "$work/lists" "$work/compiled" "$work/bundle" "$work/profile"

# Stock game copies can have different filename capitalization.
stock=
for candidate in "$game"/[Ss][Cc][Rr][Ii][Pp][Tt][Ss]/01_[Hh][Oo][Uu][Ss][Ee].[Bb][Aa][Tt]; do
    if [ -f "$candidate" ]; then stock=$candidate; break; fi
done
if [ -z "$stock" ]; then
    echo "The GOG game copy does not have Scripts/01_house.bat."
    exit 2
fi

"$modtool" unbatch "$stock" "$work/bin" --lists "$work/lists"
"$modtool" compile "$here/scripts" "$work/compiled"
base="$work/bin/scripts/01_house"
mkdir -p "$base/multiplayer"
cp "$work/compiled/01_house/house1.bin" "$base/house1.bin"
cp "$work/compiled/01_house/multiplayer/proxy.bin" "$base/multiplayer/proxy.bin"
list="$work/lists/01_house.lst"
printf '\nscripts\\01_house\\multiplayer\\proxy.bin\n' >> "$list"
"$modtool" batch "$work/bin" "$list" "$work/bundle"

exec env DCOTE_MP_SEAT="$seat" DCOTE_MP_ADDRESS="$address" DCOTE_MP_CODE="$code" \
    DCOTE_MP_BUNDLE="$work/bundle/01_house.bat" DCOTE_MP_PROFILE="$work/profile" \
    "$runtime" CoCMainWin32.exe "$game"
