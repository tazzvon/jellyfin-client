#!/usr/bin/env python3
"""Build an Arch Linux binary package (.pkg.tar.zst) for FroggyFin without needing makepkg.
Usage: python3 packaging/arch/build_pkg.py [output_dir]
"""
import pathlib, shutil, subprocess, sys, tarfile, os

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parent.parent
PKGBUILD = (HERE / 'PKGBUILD').read_text(encoding='utf-8')
def val(key):
    for line in PKGBUILD.splitlines():
        if line.startswith(key + '='):
            return line.split('=', 1)[1].strip().strip("'\"")
    return ''
pkgname = val('pkgname') or 'froggyfin'
pkgver = val('pkgver')
pkgrel = val('pkgrel') or '1'
pkgdesc = val('pkgdesc')
url = val('url')
license_ = val('license').strip('()').replace("'", '')
replaces_ = val('replaces').strip('()').replace("'", '').split()
conflicts_ = val('conflicts').strip('()').replace("'", '').split()

out_dir = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else REPO / 'dist')
out_dir.mkdir(parents=True, exist_ok=True)
stage = out_dir / f'.stage-{pkgver}'
if stage.exists(): shutil.rmtree(stage)
root = stage / 'root'
app = root / 'usr' / 'lib' / pkgname
app.mkdir(parents=True)
for f in ('main.js', 'native.js', 'preload.js', 'host.js', 'package.json'):
    shutil.copy2(REPO / 'linux' / f, app / f)
subprocess.run([sys.executable, str(REPO / 'packaging' / 'prepare_web.py'), str(REPO / 'web'), str(app / 'web')], check=True)
for p in (app / 'web').rglob('*'):
    p.chmod(0o755 if p.is_dir() else 0o644)
(root / 'usr' / 'bin').mkdir(parents=True, exist_ok=True)
shutil.copy2(HERE / 'froggyfin', root / 'usr' / 'bin' / 'froggyfin')
os.chmod(root / 'usr' / 'bin' / 'froggyfin', 0o755)
(root / 'usr' / 'share' / 'applications').mkdir(parents=True, exist_ok=True)
shutil.copy2(HERE / 'froggyfin.desktop', root / 'usr' / 'share' / 'applications' / 'froggyfin.desktop')
(root / 'usr' / 'share' / 'icons' / 'hicolor' / '512x512' / 'apps').mkdir(parents=True, exist_ok=True)
shutil.copy2(REPO / 'web' / 'www' / 'icon-512.png', root / 'usr' / 'share' / 'icons' / 'hicolor' / '512x512' / 'apps' / 'froggyfin.png')
(root / 'usr' / 'share' / 'licenses' / pkgname).mkdir(parents=True, exist_ok=True)
shutil.copy2(REPO / 'LICENSE', root / 'usr' / 'share' / 'licenses' / pkgname / 'LICENSE')
(app / 'flavor').write_text('arch\n', encoding='utf-8')

pkginfo = f"""pkgname = {pkgname}
pkgbase = {pkgname}
pkgver = {pkgver}-{pkgrel}
pkgdesc = {pkgdesc}
url = {url}
builddate = {int(__import__('time').time())}
packager = tazzvon <noreply@github.com>
size = {sum(p.stat().st_size for p in root.rglob('*') if p.is_file())}
arch = any
license = {license_}
depend = electron
depend = mpv
optdepend = gnome-keyring: saved sign-in
optdepend = kwallet: saved sign-in on KDE
""" + ''.join(f'replaces = {r}\n' for r in replaces_) + ''.join(f'conflict = {c}\n' for c in conflicts_)
(stage / '.PKGINFO').write_text(pkginfo, encoding='utf-8')
name = f"{pkgname}-{pkgver}-{pkgrel}-any.pkg.tar.zst"
pk = out_dir / name
tar_path = stage / 'pkg.tar'
with tarfile.open(tar_path, 'w', format=tarfile.GNU_FORMAT) as t:
    t.add(stage / '.PKGINFO', arcname='.PKGINFO')
    for p in sorted(root.rglob('*')):
        t.add(p, arcname=str(p.relative_to(root)), recursive=False)
subprocess.run(['zstd', '-q', '-f', '-19', '-o', str(pk), str(tar_path)], check=True)
shutil.rmtree(stage)
print(pk, pk.stat().st_size)
