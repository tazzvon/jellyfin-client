#!/usr/bin/env python3
"""Prepare assets and publish self-contained Windows exe; stage release files."""
import pathlib, subprocess, shutil, sys, zipfile, os

BASE = pathlib.Path(__file__).resolve().parent.parent
VERSION = "0.1.51"
subprocess.run([sys.executable, str(BASE / "tools" / "prepare_assets.py")], check=True)
dotnet = os.environ.get("DOTNET") or shutil.which("dotnet")
if not dotnet:
    cand = pathlib.Path.home() / ".dotnet" / "dotnet"
    if cand.exists(): dotnet = str(cand)
if not dotnet:
    sys.exit("dotnet not found: install the .NET SDK or set the DOTNET environment variable")
out = BASE / "publish"
if out.exists(): shutil.rmtree(out)
cmd = [dotnet, "publish", str(BASE / "src" / "Tazzfin.csproj"), "-c", "Release", "-r", "win-x64",
       "--self-contained", "true", "-o", str(out), "/p:DebugType=none"]
print(" ".join(cmd)); subprocess.run(cmd, check=True)
for x in out.glob("*.xml"):
    x.unlink()
exe = out / "FroggyFin.exe"
print("exe", exe, exe.stat().st_size if exe.exists() else "MISSING")
if not exe.exists(): sys.exit(1)
mpv_src = BASE / "runtime" / "mpv"
if mpv_src.exists():
    shutil.copytree(mpv_src, out / "mpv", dirs_exist_ok=True)
for f in ["install.cmd", "install.ps1", "uninstall.cmd", "uninstall.ps1", "README-PC.txt", "LICENSE.txt", "MPV-NOTICE.txt"]:
    src = BASE / "release" / f
    if src.exists(): shutil.copy2(src, out / f)
# release zip
zpath = BASE / "dist" / f"FroggyFin-PC-{VERSION}.zip"
zpath.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(zpath, "w", zipfile.ZIP_DEFLATED) as z:
    for p in sorted(out.rglob("*")):
        if p.is_file(): z.write(p, p.relative_to(out))
print("release zip", zpath, zpath.stat().st_size)
