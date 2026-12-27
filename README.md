# FrogFin

FrogFin is an independent, clean-room desktop client for [Jellyfin](https://jellyfin.org). It is a small Windows app (.NET WinForms shell) that hosts its own web UI inside Microsoft Edge WebView2 and talks directly to your own Jellyfin server — Live TV with a full guide, DVR recording and schedule editing, movies/TV libraries, search, favorites, and optional requests through Seerr and Sonarr.

It is **not affiliated with or endorsed by Jellyfin or Moonfin**.

Free software under the **GNU General Public License v2.0** — see [LICENSE](LICENSE).

![Home](docs/screenshots/home.jpg)
![Live TV guide](docs/screenshots/guide.jpg)

## Features

- **Live TV guide** — channel grid with sorting and filters, program details, one-click Record and Record series (rule editor for new-only/all, channel, days, padding, keep-up-to), channel search and remember-last-filter.
- **DVR** — Schedule page with day / week / series views, calendar, multi-select delete, and edit dialogs for single recordings and series rules.
- **Libraries** — Movies and TV with detail popups, resume/start-over, favorites and recordings management.
- **Pre-Recorded** (optional, needs the *Sonarr Subscriptions* server plugin) — browse and request movies/series through Seerr, request status, with cancel.
- **Search** across libraries, live TV, channels and requests.
- **Player** with HLS playback, subtitles, audio track and playback quality menus, plus "up next" episode autoplay.
- **Extensions** (optional, needs the *Tazzfin Hub* server plugin) — Photos and Zabbix views.
- **Settings** — color themes, playback defaults, Live TV defaults, performance/cache controls, and an **Advanced** area for server/network, plugin connections and API keys, diagnostics and logs.
- **In-app updates** (Windows build) — checks GitHub Releases with SHA-256 verification before replacing anything.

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
- In-app updates read `UpdateService.Repo` (`owner/repo` on GitHub). Until a real slug is set the Updates page reports that the update source is not configured. Each release is expected to be tagged `v<version>` with a `FrogFin-PC-<version>.zip` asset and a `sha256.txt` asset (GitHub's asset digest is also accepted).
- The Windows shell is still named `Tazzfin` internally (namespace, `/TazzfinWeb/` URL prefix and `Tazzfin.local` local origin) for compatibility with existing installs and the server-side plugins.

## License

GNU General Public License v2.0. See [LICENSE](LICENSE) and `release/LICENSE.txt`.

FrogFin is an independent clean-room project. Jellyfin and Moonfin are trademarks of their respective owners; this project is not affiliated with or endorsed by either.
