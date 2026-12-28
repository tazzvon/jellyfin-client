# FroggyFin

FroggyFin is an independent, clean-room desktop client for [Jellyfin](https://jellyfin.org). It is a small Windows app (.NET WinForms shell) that hosts its own web UI inside Microsoft Edge WebView2 and talks directly to your own Jellyfin server — Live TV with a full guide, DVR recording and schedule editing, movies/TV libraries, search, favorites, and optional requests through Seerr and Sonarr.

It is **not affiliated with or endorsed by Jellyfin or Moonfin**.

Free software under the **GNU General Public License v2.0** — see [LICENSE](LICENSE).

![Home](docs/screenshots/home.jpg)
![Live TV guide](docs/screenshots/guide.jpg)

## Why FroggyFin is different

The parts FroggyFin was built around — the stock Jellyfin apps and most third-party clients don't do these:

- **Full DVR editing in the client.** Jellyfin's server API can edit timers and series rules, but the stock apps only create and cancel them. FroggyFin edits both: single recordings (start/stop padding, keep-until, priority, cancel) and series rules (new episodes only / all episodes, this channel / any channel, every day / weekdays / weekends, keep up to N, skip episodes already in your library, priority, cancel).
- **One Schedule for everything.** Your Jellyfin DVR timers and series rules are merged with Sonarr's upcoming episodes and Radarr's upcoming movies in one Day / Week / Series calendar with month view, Series/Movies/channel filters, live-recording markers and multi-select delete — no hopping between the DVR page and a Sonarr/Radarr calendar.
- **A guide built for big lineups.** Built for 1,000+ channel playlists: sort channels by number, name or Favorites first; filter the whole guide to Favorites, Movies, Kids, Sports, News, Music or **Schedule** (only channels you have recordings on); jump to a channel or program from search; FroggyFin remembers your last sort and filter. The current program carries a live progress bar.
- **Pre-Recorded without opening a browser.** Browse Seerr's trending/popular movies and series and request them from inside the client, then follow Request Status with live download progress and cancel. (Optional *Sonarr Subscriptions* server plugin.)
- **Extensions in the client.** With the optional *Tazzfin Hub* server plugin, your Jellyfin server publishes extension views the client renders natively — a Photos library (folders, grid, slideshow, options) and a Zabbix monitoring dashboard — rather than hard-coded pages.
- **The same clean-room UI everywhere.** One interface runs as the Windows desktop app, an installable PWA served straight from Jellyfin (*Tazzfin Web* plugin), and the Roku app — same layout, themes, shortcuts and settings.
- **A Windows app that behaves like one.** Run `FrogFin.exe` and it installs per-user (Start Menu + Desktop shortcuts, entry in Settings → Apps with its own uninstaller, no admin prompt). The access token is stored with Windows DPAPI, the UI is a strict-CSP local bundle with no telemetry, and updates come from GitHub Releases with SHA-256 verification.

## Features

- **Live TV guide** — channel grid, program details, one-click Record / Record series, channel search, Favorites-first sorting and filters.
- **Libraries** — Movies and TV with detail popups, resume/start-over, favorites, and recordings management.
- **Search** across libraries, live TV programs, channels, Sonarr and Seerr at once.
- **Player** — HLS playback with subtitles, audio-track and playback-quality menus, plus "up next" episode autoplay.
- **Settings** — colour themes, playback defaults, Live TV defaults, performance/cache controls, and an **Advanced** area (server & network, performance, plugin connections and API keys, diagnostics and logs), plus Updates, Account and About.
- **In-app updates** (Windows build) — checks this repo's GitHub Releases; SHA-256 verified before replacing anything.

## Screenshots

| | |
| --- | --- |
| ![Sign in](docs/screenshots/login.jpg) | ![Schedule](docs/screenshots/schedule.jpg) |
| ![Settings](docs/screenshots/settings.jpg) | ![Player](docs/screenshots/player.jpg) |

## Install (Windows 10/11 x64)

1. Download `FrogFin-PC-<version>.zip` from the Releases page and extract it.
2. Double-click **`FrogFin.exe`**. It offers to install itself: copies to `%LOCALAPPDATA%\Programs\FroggyFin`, adds Start Menu and Desktop shortcuts, and registers **FroggyFin** under *Settings → Apps → Installed apps* / *Add or Remove Programs* with a working uninstaller (per-user, HKCU — no administrator rights needed). Choose **Run without installing** to keep using it straight from the folder instead.
3. Start FroggyFin and enter your Jellyfin server address. HTTPS is recommended; plain HTTP requires an explicit confirmation. Invalid or self-signed certificates are rejected.

Scripted or silent installs: run `install.cmd` / `install.ps1`. Uninstall from *Settings → Apps*, or run `FrogFin.exe --uninstall`. `FrogFin.exe --portable` skips the install prompt.

**Requirements:** Windows 10/11 x64 and the Microsoft Edge WebView2 Runtime (preinstalled on Windows 11; otherwise install the Evergreen Runtime from Microsoft).

**Unsigned build:** Windows SmartScreen or antivirus software may warn about an unknown publisher. Code signing is planned. Verify the SHA-256 of the download before running it.

## Optional server plugins

FroggyFin works with a stock Jellyfin server. These optional Jellyfin plugins (installed on your server, not shipped here) unlock extra features:

| Plugin | Unlocks |
| --- | --- |
| Sonarr Subscriptions | Pre-Recorded browsing/requests (Seerr), request status, Sonarr-backed series rules |
| Tazzfin Hub | Extensions page (Photos, Zabbix) |
| Tazzfin Web | Serves this same web UI from the Jellyfin server for browsers |

Server plugin names and endpoints (for example `/TazzfinWeb`, `/TazzfinHub`) keep their original names.

## Privacy and security

- FroggyFin is a client only: it changes nothing on your Jellyfin server unless you use a feature that asks the server to (record, request, refresh guide, etc.).
- The Jellyfin access token and device ID are encrypted with Windows DPAPI (current user) under `%LOCALAPPDATA%\FroggyFin`. Signing out or uninstalling removes them.
- No telemetry, analytics or crash uploads.
- No third-party scripts: the UI is a strict-CSP local bundle.

## Repository layout

| Path | Contents |
| --- | --- |
| `web/` | Shared web UI used by every desktop build (`tazzfin.html`, `www/app.js`, `app.css`, icons, themes) |
| `windows/` | Windows shell — .NET source (`src/Tazzfin.csproj`, output `FrogFin.exe`), installer scripts (`release/`), build scripts (`tools/`) |
| `linux/` | Linux desktop host — Electron shell (`main.js`, `preload.js`, `host.js`, `package.json`) that loads the same `web/` UI |
| `packaging/arch/` | Arch Linux packaging (`PKGBUILD`, launcher `frogfin`, `frogfin.desktop`) |
| `packaging/debian/` | Debian/Ubuntu packaging (`control`, `frogfin.desktop`, `build-deb.sh`) |
| `packaging/prepare_web.py` | Builds the flat web bundle the Linux builds load from `web/` |
| `docs/screenshots/` | Images used in this README |

Built downloads are attached to GitHub Releases, not committed to the repository.

## Build from source

### Windows

Requirements: .NET SDK 10, Python 3.

```bash
python windows/tools/publish_pc.py
```

This copies `web/` into `windows/assets/` (rewriting `/TazzfinWeb/` paths to `/`), zips it to `windows/assets.zip`, publishes a self-contained win-x64 build to `windows/publish/`, stages the release scripts, and writes `windows/dist/FrogFin-PC-<version>.zip`. Set `DOTNET` if `dotnet` is not on `PATH`.

### Linux (Electron host)

The Linux host runs the same `web/` UI; `main.js` expects the prepared bundle in `web/` beside it (use `packaging/prepare_web.py`). The version lives in `linux/package.json`.

### Debian / Ubuntu (.deb)

Requirements: `python3`, `curl`, `unzip`, `dpkg-deb` (Electron 45.8.2 is downloaded from GitHub Releases during the build).

```bash
packaging/debian/build-deb.sh [output_dir]
```

Builds `frogfin_<version>_amd64.deb` with `/opt/frogfin` (Electron runtime + `linux/` host + prepared `web/` bundle), `/usr/bin/frogfin`, the desktop entry and the icon.

### In-app updates (Linux)

The Linux host checks the same GitHub repository as the Windows build (`REPO` in `linux/main.js`). Release assets are chosen by install flavor (written to `/opt/frogfin/flavor` or `/usr/lib/frogfin/flavor` by the packagers):

- `deb` builds download `frogfin_<version>_amd64.deb`, verify the GitHub SHA-256 digest, and install it with `pkexec apt-get install -y <file>` (or `dpkg -i`).
- `arch` builds download `frogfin-<version>-source.tar.gz`, verify it, build the package with `makepkg -s --noconfirm --needed` and install it with `pkexec pacman -U --noconfirm <pkg>`.

### Arch Linux

From a checkout:

```bash
cd packaging/arch && makepkg -si
```

The `PKGBUILD` packages `linux/` sources with the `web/` UI built by `packaging/prepare_web.py` and depends on the system `electron` package.

## Release notes for maintainers

- Versions: `windows/src/Tazzfin.csproj` (`Version`, `AssemblyVersion`, `FileVersion`), `windows/tools/publish_pc.py` (`VERSION`), `windows/release/README-PC.txt` header, `linux/package.json`, `packaging/arch/PKGBUILD` (`pkgver`) and `packaging/debian/control`.
- In-app updates read `UpdateService.Repo` (set to `tazzvon/jellyfin-client`). Each release is tagged `v<version>` with a `FrogFin-PC-<version>.zip` asset and a `sha256.txt` asset; GitHub's asset digest is also accepted. The updater only accepts assets whose name starts with `FrogFin-PC-` and ends in `.zip`.
- Release assets: the Windows zip, the `.deb`, and a source tarball (`frogfin-<version>-source.tar.gz`, GPL-2.0-only requires offering the matching source). Do not publish extra `.zip` assets on Windows releases and always keep the Windows zip in the latest release so Windows users update cleanly.
- The Windows shell is still named `Tazzfin` internally (namespace, `/TazzfinWeb/` URL prefix and `Tazzfin.local` local origin) for compatibility with existing installs and the server-side plugins.

## License

GNU General Public License v2.0. See [LICENSE](LICENSE) and `release/LICENSE.txt`.

FroggyFin is an independent clean-room project. Jellyfin and Moonfin are trademarks of their respective owners; this project is not affiliated with or endorsed by either.
