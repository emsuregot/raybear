#!/bin/sh
set -eu
cd "$(dirname "$0")"
pkg=$(mktemp -d)
trap 'rm -rf "$pkg"' EXIT
mkdir -p "$pkg/DEBIAN" "$pkg/usr/bin" "$pkg/usr/share/applications" "$pkg/usr/share/pixmaps" "$pkg/usr/share/raybear" "$pkg/usr/share/doc/raybear"
chmod 755 "$pkg"
cat > "$pkg/DEBIAN/control" <<'META'
Package: raybear
Version: 0.1.0-1
Architecture: all
Section: utils
Priority: optional
Maintainer: Raybear Project <emsuregot@users.noreply.github.com>
Depends: python3 (>= 3.9), python3-gi, gir1.2-gtk-3.0, dbus-session-bus
Recommends: pulseaudio-utils, fonts-firacode
Suggests: playerctl
Description: Minimal GTK app launcher for Linux Mint Xfce
 Search desktop applications, run timers and open custom web links.
META
cp -r samples *.wav raybear.png core.py raybear.py "$pkg/usr/share/raybear/"
cp raybear.png "$pkg/usr/share/pixmaps/"
cp raybear.desktop "$pkg/usr/share/applications/"
cp README.md "$pkg/usr/share/doc/raybear/"
cat > "$pkg/usr/bin/raybear" <<'EOF2'
#!/bin/sh
exec /usr/bin/python3 -B -E -s /usr/share/raybear/raybear.py "$@"
EOF2
chmod 755 "$pkg/usr/bin/raybear"
dpkg-deb -Zxz --root-owner-group --build "$pkg" ../raybear_0.1.0-1_all.deb
