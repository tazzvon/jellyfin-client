FroggyFin Desktop 0.1.79 (Windows x64 — portable folder)
=====================================================
Note: This build is unsigned. Windows SmartScreen/antivirus may warn about
an unknown publisher. That is expected for unsigned binaries; verify the
source/hash and do not disable antivirus. Code signing is planned.

Requirements: Windows 10/11 x64, Microsoft Edge WebView2 Runtime
(available by default on Windows 11; otherwise install the Evergreen
Runtime from https://developer.microsoft.com/microsoft-edge/webview2/).

Install:
  Extract this zip and run FroggyFin.exe. FroggyFin offers to install itself for
  your Windows account: it copies itself to %LOCALAPPDATA%\Programs\FroggyFin,
  creates Start Menu and Desktop shortcuts, and adds FroggyFin to Settings >
  Apps (Add or Remove Programs) with a working uninstaller. No administrator
  rights are required. Existing saved sign-in data is carried over, and old
  Tazzfin shortcuts/folders are cleaned up.
  Choose "Run without installing" to use it straight from this folder, or run
  install.cmd / install.ps1 (or FroggyFin.exe --portable) for a scripted install
  or to skip the prompt.

First run:
  Enter your Jellyfin server address. HTTPS is recommended. HTTP requires
  checking the confirmation box. Self-signed/invalid certificates are
  rejected; certificate verification is never disabled.

Security:
  The FroggyFin UI and assets are bundled inside FroggyFin.exe; no Tazzfin-Web
  plugin is required on the server. The Jellyfin access token and device
  ID are encrypted with Windows DPAPI (CurrentUser) under
  %LOCALAPPDATA%\FroggyFin and are removed on sign-out/uninstall.
  No telemetry or crash uploads are performed.

Optional server plugins:
  Sonarr Subscriptions, Tazzfin Hub, Photos and Zabbix remain optional and
  are detected automatically when installed on the server.

Reset:
  Run: FroggyFin.exe --reset   (clears saved server + encrypted credentials).

Uninstall:
  Use Settings -> Apps -> FroggyFin -> Uninstall, or run uninstall.cmd.


Native playback (mpv):
  FroggyFin plays video through mpv, launched with the mpv\mpv.exe bundled in this folder
  (GPL-2.0-or-later; see MPV-NOTICE.txt). Playback opens in a fullscreen mpv window with
  its own on-screen controls (space = pause, arrow keys = seek, q = stop). mpv handles
  HEVC/H.265, AV1, AC-3/E-AC-3 and other codecs directly, so Jellyfin can direct-play
  HEVC live channels instead of transcoding. Progress and pause state are reported to
  Jellyfin from FroggyFin while mpv plays.

License: GNU GPL v2 (see LICENSE.txt). FroggyFin is an independent clean-room
project and is not affiliated with Jellyfin or Moonfin.
