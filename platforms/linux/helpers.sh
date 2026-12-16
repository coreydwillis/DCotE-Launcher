#!/bin/sh
# Gets the programs that come with the launcher, into helpers/:
#   innoextract        reads GOG's offline backup installer. Built here, with the patches that the macOS launcher uses
#   DCoTE_Recomp       the Linux version of the game's program, the build in recomp.json
#   dcotemod           applies mod packs. Built here from DCoTE Mod Studio's sources
# build.sh runs it. Needs CMake, g++, zstd, the .NET 9 SDK, and the static libraries of Boost and liblzma (Ubuntu: sudo apt
# install cmake g++ zstd zlib1g-dev libbz2-dev libzstd-dev liblzma-dev libboost-{iostreams,filesystem,date-time,system,program-options}-dev).
set -eu
cd "$(dirname "$0")"
mkdir -p helpers/licenses

get() {   # <url> <SHA-256> <file>
    [ -f "$3" ] || curl -fsSL --retry 3 -o "$3" "$1"
    echo "$2  $3" | sha256sum -c - > /dev/null || { rm -f "$3"; echo "$1 isn't the expected file"; exit 1; }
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
    cmake -S "$work/innoextract-1.9" -B "$work/build" -DCMAKE_BUILD_TYPE=Release -DUSE_STATIC_LIBS=ON \
        > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
    # what Boost needs is named as -l or as .so, which takes the dynamic libraries: name the static ones
    libs=$(g++ -print-multiarch)
    for l in z bz2 zstd; do
        sed -i -E "s#( -l$l|[^ ]*/lib$l\.so)( |\$)# /usr/lib/$libs/lib$l.a\2#g" "$work/build/CMakeFiles/innoextract.dir/link.txt"
    done
    cmake --build "$work/build" -j "$(nproc)" > "$work/log" 2>&1 || { tail -50 "$work/log"; exit 1; }
    # it must run on a computer without these libraries
    if ldd "$work/build/innoextract" | grep -E "boost|lzma|bz2|zstd|libz\."; then
        cat "$work/build/CMakeFiles/innoextract.dir/link.txt"; echo "innoextract needs libraries that aren't everywhere"; exit 1
    fi
    strip "$work/build/innoextract"
    cp "$work/innoextract-1.9/LICENSE" helpers/licenses/innoextract-zlib.txt
    for l in liblzma:xz libbz2:bzip2 libzstd:zstd zlib1g:zlib; do cp "/usr/share/doc/${l%:*}-dev/copyright" "helpers/licenses/${l#*:}.txt"; done
    curl -fsSL --retry 3 -o helpers/licenses/Boost.txt https://www.boost.org/LICENSE_1_0.txt
    cp "$work/build/innoextract" helpers/
    rm -rf "$work"
fi

value() { sed -n "s/^ *\"$1\": \"\(.*\)\",*$/\1/p" recomp.json; }
version=$(value version)
if [ "$(cat helpers/recomp-version 2> /dev/null)" != "$(value sha256)" ]; then
    echo "== DCoTE Recomp $version"
    get "https://github.com/coreydwillis/DCotE-Recomp/releases/download/$version/$(value file)" "$(value sha256)" helpers/recomp.tar.zst
    rm -rf helpers/DCoTE_Recomp
    tar --zstd -xf helpers/recomp.tar.zst -C helpers
    rm helpers/recomp.tar.zst
    value sha256 > helpers/recomp-version
fi

# GitHub sometimes drops a clone part way: try again
clone() { for try in 1 2 3; do rm -rf "$2"; git clone -q "$1" "$2" && return 0; sleep $((try * 15)); done; return 1; }
mods=$(tr -d ' \r\n' < ../dcotemod.commit)   # of DCoTE-mods, the same for every system
if [ "$(cat helpers/dcotemod-version 2> /dev/null)" != "$mods" ]; then
    echo "== dcotemod $mods"
    work=$(mktemp -d)
    clone https://github.com/coreydwillis/DCoTE-mods "$work"
    git -C "$work" checkout -q "$mods"
    rm -rf helpers/dcotemod helpers/licenses/dcotemod
    # invariant: not every computer has the ICU library
    dotnet publish "$work/src/DCoTEMod/DCoTEMod.csproj" -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true \
        -p:InvariantGlobalization=true -p:DebugType=none -o helpers/dcotemod > "$work/log" 2>&1 || { tail -50 "$work/log"; exit 1; }
    cp "$work/LICENSE" helpers/licenses/dcotemod-MIT.txt
    cp -R "$work/third_party/notices" helpers/licenses/dcotemod
    rm -rf "$work"
    echo "$mods" > helpers/dcotemod-version
fi
