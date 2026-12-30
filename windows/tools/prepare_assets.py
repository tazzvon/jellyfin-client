#!/usr/bin/env python3
"""Copy the FroggyFin web UI into the desktop app's assets/ folder and rewrite /TazzfinWeb/ paths to /.

Source: web/ next to this project (the web UI lives in the repo so a clone builds standalone).
If web/ is missing, falls back to a sibling Tazzfin web plugin checkout (development layout).
"""
import pathlib, zipfile, shutil, sys

BASE = pathlib.Path(__file__).resolve().parent.parent
REPO = BASE.parent
WEB = REPO / "web"
if not (WEB / "tazzfin.html").is_file():
    dev = REPO.parent / "jellyfin-tazzfin-web" / "src" / "Jellyfin.Plugin.TazzfinWeb"
    if (dev / "tazzfin.html").is_file():
        WEB = dev
if not (WEB / "tazzfin.html").is_file():
    sys.exit("web UI sources not found (expected web/tazzfin.html in this project)")

OUT = BASE / "assets"
if OUT.exists(): shutil.rmtree(OUT)
OUT.mkdir(parents=True)
def rewrite(s):
    return s.replace("/TazzfinWeb/", "/")
html = rewrite((WEB / "tazzfin.html").read_text(encoding="utf-8"))
(OUT / "index.html").write_text(html, encoding="utf-8")
for name in ["app.js", "app.css", "hls.min.js", "mpegts.min.js", "manifest.webmanifest", "sw.js"]:
    s = (WEB / "www" / name).read_text(encoding="utf-8")
    (OUT / name).write_text(rewrite(s), encoding="utf-8")
for name in ["icon-192.png", "icon-512.png", "logo.png", "frog.png"]:
    shutil.copy2(WEB / "www" / name, OUT / name)
for p in (WEB / "images" / "bg").glob("*.png"):
    (OUT / "bg").mkdir(exist_ok=True)
    shutil.copy2(p, OUT / "bg" / p.name)
zip_path = OUT.parent / "assets.zip"
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
    for p in sorted(OUT.rglob("*")):
        if p.is_file(): z.write(p, p.relative_to(OUT))
print("assets", sum(1 for p in OUT.rglob("*") if p.is_file()), "zip", zip_path.stat().st_size)
