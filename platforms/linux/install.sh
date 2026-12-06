#!/bin/sh
# Installs the Linux launcher (preview) for the current user, or removes it again.
#   ./install.sh                  installs into ~/.local
#   ./install.sh --prefix DIR     installs into DIR (for example /usr/local, as root)
#   ./install.sh --uninstall      removes it again (with the same --prefix)
# Needs Python 3.10 or later with PyGObject, GTK 4.10 or later and libadwaita 1.4 or later:
#   Debian, Ubuntu: sudo apt install python3-gi gir1.2-gtk-4.0 gir1.2-adw-1
#   Fedora:         sudo dnf install python3-gobject gtk4 libadwaita
#   Arch:           sudo pacman -S python-gobject gtk4 libadwaita
set -eu
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
appid=io.github.coreydwillis.DCoTELauncher
prefix="$HOME/.local"
uninstall=0
while [ $# -gt 0 ]; do
    case "$1" in
        --prefix) prefix="$2"; shift 2 ;;
        --uninstall) uninstall=1; shift ;;
        *) echo "Unknown option: $1" >&2; exit 2 ;;
    esac
done

lib="$prefix/share/dcote-launcher"
bin="$prefix/bin/dcote-launcher"
desktop="$prefix/share/applications/$appid.desktop"
metainfo="$prefix/share/metainfo/$appid.metainfo.xml"
icon="$prefix/share/icons/hicolor/scalable/apps/$appid.svg"

if [ "$uninstall" = 1 ]; then
    rm -rf "$lib"
    rm -f "$bin" "$desktop" "$metainfo" "$icon"
    echo "Removed the launcher from $prefix."
    exit 0
fi

python3 -c 'import gi; gi.require_version("Gtk", "4.0"); gi.require_version("Adw", "1"); from gi.repository import Adw, Gtk' 2>/dev/null || {
    echo "PyGObject with GTK 4 and libadwaita is missing. See the top of this script for the packages." >&2
    exit 1
}

rm -rf "$lib"
mkdir -p "$lib" "$(dirname "$bin")" "$(dirname "$desktop")" "$(dirname "$metainfo")" "$(dirname "$icon")"
cp -R "$here/dcote_launcher" "$lib/"
find "$lib" -name __pycache__ -type d -prune -exec rm -rf {} +
mkdir -p "$lib/dcote_launcher/data"
cp -R "$root/platforms/shared" "$lib/dcote_launcher/data/shared"
cat > "$bin" <<WRAPPER
#!/bin/sh
PYTHONPATH="$lib\${PYTHONPATH:+:\$PYTHONPATH}" exec python3 -m dcote_launcher "\$@"
WRAPPER
chmod +x "$bin"
cp "$here/data/$appid.desktop" "$desktop"
cp "$here/data/$appid.metainfo.xml" "$metainfo"
cp "$root/assets/icon.svg" "$icon"
command -v update-desktop-database > /dev/null && update-desktop-database "$prefix/share/applications" 2> /dev/null || true
echo "Installed. Start it from your app menu or with: dcote-launcher"
