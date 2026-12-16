#!/bin/sh
# Gets the programs that go in the app's Contents/Helpers, into helpers/:
#   innoextract        reads GOG's offline backup installer. Built here, with the patches Homebrew uses
#   DCoTE Recomp.app   the macOS version of the game's program, the release in recomp.json
#   dcotemod           applies mod packs. Built here from DCoTE Mod Studio's sources
# build.sh runs it. Needs CMake, boost and xz from Homebrew (brew install cmake boost xz), and the .NET 9 SDK.
set -eu
cd "$(dirname "$0")"
mkdir -p helpers/licenses

# GitHub sometimes drops a clone part way: try again
clone() { for try in 1 2 3; do rm -rf "$2"; git clone -q "$1" "$2" && return 0; sleep $((try * 15)); done; return 1; }

get() {   # <url> <SHA-256> <file>
    [ -f "$3" ] || curl -fsSL --retry 4 --retry-all-errors --retry-delay 5 -o "$3" "$1"
    echo "$2  $3" | shasum -a 256 -c - > /dev/null || { rm -f "$3"; echo "$1 isn't the expected file"; exit 1; }
}

if [ ! -x helpers/innoextract ]; then
    echo "== innoextract"
    work=$(mktemp -d)
    repo=https://github.com/dscharrer/innoextract
    get https://constexpr.org/innoextract/files/innoextract-1.9.tar.gz \
        6344a69fc1ed847d4ed3e272e0da5998948c6b828cb7af39c6321aba6cf88126 "$work/source.tar.gz"
    get "$repo/commit/83d0bf4365b09ddd17dddb400ba5d262ddf16fb8.patch?full_index=1" \
        fe5299d1fdea5c66287aef2f70fee41d86aedc460c5b165da621d699353db07d "$work/1.patch"
    get "$repo/commit/264c2fe6b84f90f6290c670e5f676660ec7b2387.patch?full_index=1" \
        f968a9c0521083dd4076ce5eed56127099a9c9888113fc50f476b914396045cc "$work/2.patch"
    get "$repo/commit/882796e0e9b134b02deeaae4bbfe92920adb6fe2.patch?full_index=1" \
        d5af3e86eb2b74bff559885440d330678e5dbb028ce165bb836ddb14224af201 "$work/3.patch"
    tar -xf "$work/source.tar.gz" -C "$work"
    for n in 1 2 3; do patch -s -p1 -d "$work/innoextract-1.9" < "$work/$n.patch"; done
    cmake -S "$work/innoextract-1.9" -B "$work/build" -DCMAKE_BUILD_TYPE=Release -DCMAKE_OSX_DEPLOYMENT_TARGET=26.0 \
        -DUSE_STATIC_LIBS=ON -DCMAKE_PREFIX_PATH="$(brew --prefix)" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
    # Homebrew's boost names xz and zstd as -l, which takes the dynamic libraries: name the static ones
    sed -i '' -e "s# -llzma# $(brew --prefix xz)/lib/liblzma.a#g" -e "s# -lzstd# $(brew --prefix zstd)/lib/libzstd.a#g" \
        "$work/build/CMakeFiles/innoextract.dir/link.txt"
    cmake --build "$work/build" > "$work/log" 2>&1 || { tail -50 "$work/log"; exit 1; }
    # it must run on a Mac without Homebrew
    if otool -L "$work/build/innoextract" | tail -n +2 | grep -v -E "^\s*/(usr/lib|System)/"; then
        echo "innoextract needs libraries that aren't part of macOS"; exit 1
    fi
    strip "$work/build/innoextract"
    cp "$work/innoextract-1.9/LICENSE" helpers/licenses/innoextract-zlib.txt
    cp "$(brew --prefix xz)/COPYING.0BSD" helpers/licenses/xz-0BSD.txt 2> /dev/null || cp "$(brew --prefix xz)/COPYING" helpers/licenses/xz.txt
    cp "$(brew --prefix zstd)/LICENSE" helpers/licenses/zstd-BSD.txt
    curl -fsSL --retry 4 --retry-all-errors --retry-delay 5 -o helpers/licenses/Boost.txt https://www.boost.org/LICENSE_1_0.txt
    cp "$work/build/innoextract" helpers/
    rm -rf "$work"
fi

value() { sed -n "s/^ *\"$1\": \"\(.*\)\",*$/\1/p" recomp.json; }
version=$(value version)
if [ -n "$version" ] && [ "$(cat helpers/recomp-version 2> /dev/null)" != "$(value sha256)" ]; then
    echo "== DCoTE Recomp $version"
    get "https://github.com/coreydwillis/DCotE-Recomp/releases/download/$version/$(value file)" "$(value sha256)" helpers/recomp.zip
    rm -rf "helpers/DCoTE Recomp.app"
    ditto -x -k helpers/recomp.zip helpers
    rm helpers/recomp.zip
    value sha256 > helpers/recomp-version
fi

mods=$(tr -d ' \r\n' < ../dcotemod.commit)   # of DCoTE-mods, the same for every system
if [ "$(cat helpers/dcotemod-version 2> /dev/null)" != "$mods" ]; then
    echo "== dcotemod $mods"
    work=$(mktemp -d)
    clone https://github.com/coreydwillis/DCoTE-mods "$work"
    git -C "$work" checkout -q "$mods"
    rm -rf helpers/dcotemod helpers/licenses/dcotemod
    dotnet publish "$work/src/DCoTEMod/DCoTEMod.csproj" -c Release -r osx-arm64 --self-contained -p:PublishSingleFile=true \
        -p:DebugType=none -o helpers/dcotemod > "$work/log" 2>&1 || { tail -50 "$work/log"; exit 1; }
    cp "$work/LICENSE" helpers/licenses/dcotemod-MIT.txt
    cp -R "$work/third_party/notices" helpers/licenses/dcotemod
    rm -rf "$work"
    echo "$mods" > helpers/dcotemod-version
fi
