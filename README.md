# FrogFin

FrogFin is an independent, clean-room desktop client for [Jellyfin](https://jellyfin.org). It is a small Windows app (.NET WinForms shell) that hosts its own web UI inside Microsoft Edge WebView2 and talks directly to your own Jellyfin server — Live TV with a full guide, DVR recording and schedule editing, movies/TV libraries, search, favorites, and optional requests through Seerr and Sonarr.

It is **not affiliated with or endorsed by Jellyfin or Moonfin**.

Free software under the **GNU General Public License v2.0** — see [LICENSE](LICENSE).

![Home](docs/screenshots/home.jpg)
![Live TV guide](docs/screenshots/guide.jpg)

## Why FrogFin is different

The parts FrogFin was built around — the stock Jellyfin apps and most third-party clients don't do these:

- **Full DVR editing in the client.** Jellyfin's server API can edit timers and series rules, but the stock apps only create and cancel them. FrogFin edits both: single recordings (start/stop padding, keep-until, priority, cancel) and series rules (new episodes only / all episodes, this channel / any channel, every day / weekdays / weekends, keep up to N, skip episodes already in your library, priority, cancel).
- **One Schedule for everything.** Your Jellyfin DVR timers and series rules are merged with Sonarr's upcoming episodes and Radarr's upcoming movies in one Day / Week / Series calendar with month view, Series/Movies/channel filters, live-recording markers and multi-select delete — no hopping between the DVR page and a Sonarr/Radarr calendar.
- **A guide built for big lineups.** Built for 1,000+ channel playlists: sort channels by number, name or Favorites first; filter the whole guide to Favorites, Movies, Kids, Sports, News, Music or **Schedule** (only channels you have recordings on); jump to a channel or program from search; FrogFin remembers your last sort and filter. The current program carries a live progress bar.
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
2. Double-click **`FrogFin.exe`**. It offers to install itself: copies to `%LOCALAPPDATA%\Programs\FrogFin`, adds Start Menu and Desktop shortcuts, and registers **FrogFin** under *Settings → Apps → Installed apps* / *Add or Remove Programs* with a working uninstaller (per-user, HKCU — no administrator rights needed). Choose **Run without installing** to keep using it straight from the folder instead.
3. Start FrogFin and enter your Jellyfin server address. HTTPS is recommended; plain HTTP requires an explicit confirmation. Invalid or self-signed certificates are rejected.

Scripted or silent installs: run `install.cmd` / `install.ps1`. Uninstall from *Settings → Apps*, or run `FrogFin.exe --uninstall`. `FrogFin.exe --portable` skips the install prompt.

**Requirements:** Windows 10/11 x64 and the Microsoft Edge WebView2 Runtime (preinstalled on Windows 11; otherwise install the Evergreen Runtime from Microsoft).

**Unsigned build:** Windows SmartScreen or antivirus software may warn about an unknown publisher. Code signing is planned. Verify the SHA-256 of the download before running it.

## Optional server plugins

FrogFin works with a stock Jellyfin server. These optional Jellyfin plugins (installed on your server, not shipped here) unlock extra features:

| Plugin | Unlocks |
| --- | --- |
| Sonarr Subscriptions | Pre-Recorded browsing/requests (Seerr), request status, Sonarr-backed series rules |
| Tazzfin Hub | Extensions page (Photos, Zabbix) |
| Tazzfin Web | Serves this same web UI from the Jellyfin server for browsers |

Server plugin names and endpoints (for example `/TazzfinWeb`, `/TazzfinHub`) keep their original names.

## Privacy and security

- FrogFin is a client only: it changes nothing on your Jellyfin server unless you use a feature that asks the server to (record, request, refresh guide, etc.).
- The Jellyfin access token and device ID are encrypted with Windows DPAPI (current user) under `%LOCALAPPDATA%\FrogFin`. Signing out or uninstalling removes them.
- No telemetry, analytics or crash uploads.
- No third-party scripts: the UI is a strict-CSP local bundle.

## Build from source

Layout:

| Path | Contents |
| --- | --- |
| `src/` | C# source for the Windows shell (`Tazzfin.csproj` — output `FrogFin.exe`, `MainForm.cs`, `SetupForm.cs`, `Installer.cs` (self-install/uninstall), `CredStore.cs`, `Settings.cs`, `Program.cs`, `UpdateService.cs`, `app.manifest`) |
| `web/` | Web UI sources (`tazzfin.html`, `www/app.js`, `app.css`, icons, themes) — copied into the app's bundled assets at build time |
| `release/` | Installer scripts (`install.cmd`, `install.ps1`, `uninstall.cmd`, `uninstall.ps1`), `README-PC.txt`, `LICENSE.txt` |
| `tools/` | Build scripts (`prepare_assets.py`, `publish_pc.py`) |
| `docs/screenshots/` | Images used in this README |

Requirements to build: .NET SDK 10, Python 3.

```bash
python tools/publish_pc.py
```

This copies `web/` into `assets/` (rewriting `/TazzfinWeb/` paths to `/`), zips it to `assets.zip`, publishes a self-contained win-x64 build to `publish/`, stages the release scripts, and writes `dist/FrogFin-PC-<version>.zip`. Set `DOTNET` if `dotnet` is not on `PATH`.

## Release notes for maintainers

- The version lives in `src/Tazzfin.csproj` (`Version`, `AssemblyVersion`, `FileVersion`), `tools/publish_pc.py` (`VERSION`), and the header line of `release/README-PC.txt`.
- In-app updates read `UpdateService.Repo` (set to `tazzvon/jellyfin-client`). Each release is tagged `v<version>` with a `FrogFin-PC-<version>.zip` asset and a `sha256.txt` asset; GitHub's asset digest is also accepted.
- The Windows shell is still named `Tazzfin` internally (namespace, `/TazzfinWeb/` URL prefix and `Tazzfin.local` local origin) for compatibility with existing installs and the server-side plugins.

## License

GNU General Public License v2.0. See [LICENSE](LICENSE) and `release/LICENSE.txt`.

FrogFin is an independent clean-room project. Jellyfin and Moonfin are trademarks of their respective owners; this project is not affiliated with or endorsed by either.
