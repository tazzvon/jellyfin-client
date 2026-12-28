#!/bin/sh
# Build the FroggyFin .deb from a checkout of this repository.
# Needs: python3, curl, dpkg-deb. Electron is downloaded from GitHub Releases.
# Usage: packaging/debian/build-deb.sh [output_dir]
set -eu

HERE=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
REPO=$(CDPATH= cd -- "$HERE/../.." && pwd)
OUT=${1:-"$REPO/dist"}
ELECTRON_VERSION=45.8.2

VERSION=$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["version"])' "$REPO/linux/package.json")
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT INT TERM

echo "==> FroggyFin $VERSION (Electron $ELECTRON_VERSION)"

# 1. Electron runtime (linux-x64)
ZIP="$WORK/electron.zip"
URL="https://github.com/electron/electron/releases/download/v${ELECTRON_VERSION}/electron-v${ELECTRON_VERSION}-linux-x64.zip"
echo "==> downloading $URL"
curl -fsSL -o "$ZIP" "$URL"
APP="$WORK/pkg/opt/froggyfin"
mkdir -p "$APP"
python3 - "$ZIP" "$APP" <<'PY'
import os, sys, zipfile
z = zipfile.ZipFile(sys.argv[1])
z.extractall(sys.argv[2])
base = sys.argv[2]
for name in ("electron", "chrome-sandbox", "chrome_crashpad_handler"):
    p = os.path.join(base, name)
    if os.path.exists(p):
        os.chmod(p, 0o755)
for name in os.listdir(base):
    if name.endswith((".pak", ".bin", ".dat", ".so", ".so.1")) or name == "version":
        os.chmod(os.path.join(base, name), 0o644)
PY
rm -f "$APP/resources/default_app.asar" "$APP/LICENSE" "$APP/version" 2>/dev/null || true
mv "$APP/electron" "$APP/froggyfin"
chmod 755 "$APP/froggyfin"
chmod 4755 "$APP/chrome-sandbox" 2>/dev/null || true
cp "$REPO/LICENSE" "$APP/LICENSE"

# 2. App payload: shared Linux host + shared web UI
APPRES="$APP/resources/app"
mkdir -p "$APPRES"
install -m 644 "$REPO/linux/main.js" "$REPO/linux/native.js" "$REPO/linux/preload.js" "$REPO/linux/host.js" "$REPO/linux/package.json" "$APPRES/"
python3 "$REPO/packaging/prepare_web.py" "$REPO/web" "$APPRES/web"
printf 'deb' > "$APPRES/flavor"
chmod 644 "$APPRES/flavor"
find "$APPRES/web" -type d -exec chmod 755 {} +
find "$APPRES/web" -type f -exec chmod 644 {} +

# 3. Desktop integration (/usr/bin wrapper, .desktop entry, icon)
PKG="$WORK/pkg"
mkdir -p "$PKG/usr/bin" "$PKG/usr/share/applications" "$PKG/usr/share/icons/hicolor/512x512/apps"
chmod 755 "$PKG/usr/bin"
cat > "$PKG/usr/bin/froggyfin" <<'LAUNCH'
#!/bin/sh
exec /opt/froggyfin/froggyfin "$@"
LAUNCH
chmod 755 "$PKG/usr/bin/froggyfin"
install -m 644 "$HERE/froggyfin.desktop" "$PKG/usr/share/applications/froggyfin.desktop"
install -m 644 "$REPO/web/www/icon-512.png" "$PKG/usr/share/icons/hicolor/512x512/apps/froggyfin.png"

# 4. DEBIAN/control
CTL="$PKG/DEBIAN"
mkdir -p "$CTL"
sed "s/^Version: .*/Version: $VERSION/" "$HERE/control" > "$CTL/control"
SIZE=$(du -sk "$PKG" | cut -f1)
printf 'Installed-Size: %s\n' "$SIZE" >> "$CTL/control"
chmod 644 "$CTL/control"
find "$PKG" -type d -exec chmod 755 {} +

# 5. Package
mkdir -p "$OUT"
DEB="$OUT/froggyfin_${VERSION}_amd64.deb"
dpkg-deb --root-owner-group --build "$PKG" "$DEB" >/dev/null
echo "==> $DEB"
ls -l "$DEB"
