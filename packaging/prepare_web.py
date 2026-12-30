#!/usr/bin/env python3
"""Build the flat web UI bundle the Linux/Electron host loads from the shared repo web/ folder.

Usage: packaging/prepare_web.py [repo_web_dir] [out_dir]

Transforms match windows/tools/prepare_assets.py:
  - tazzfin.html -> index.html
  - /TazzfinWeb/ rewritten to /
  - www assets flattened, images/bg/* -> bg/*
"""
import pathlib
import shutil
import sys


def rewrite(text: str) -> str:
    return text.replace("/TazzfinWeb/", "/")


def build(web: pathlib.Path, out: pathlib.Path) -> int:
    if not (web / "tazzfin.html").is_file():
        sys.exit(f"web UI sources not found: {web}/tazzfin.html")
    if out.exists():
        shutil.rmtree(out)
    out.mkdir(parents=True)
    (out / "index.html").write_text(rewrite((web / "tazzfin.html").read_text(encoding="utf-8")), encoding="utf-8")
    for name in ["app.js", "app.css", "hls.min.js", "mpegts.min.js", "manifest.webmanifest", "sw.js"]:
        (out / name).write_text(rewrite((web / "www" / name).read_text(encoding="utf-8")), encoding="utf-8")
    for name in ["icon-192.png", "icon-512.png", "logo.png", "frog.png"]:
        shutil.copy2(web / "www" / name, out / name)
    bg_out = out / "bg"
    bg_out.mkdir(exist_ok=True)
    for p in sorted((web / "images" / "bg").glob("*.png")):
        shutil.copy2(p, bg_out / p.name)
    return sum(1 for p in out.rglob("*") if p.is_file())


if __name__ == "__main__":
    repo = pathlib.Path(__file__).resolve().parent.parent
    web = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else repo / "web"
    out = pathlib.Path(sys.argv[2]) if len(sys.argv) > 2 else repo / "build" / "web"
    n = build(web, out)
    print(f"web bundle: {n} files -> {out}")
