// SPDX-License-Identifier: GPL-2.0-only
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Tazzfin;

internal sealed class UpdateInfo
{
    public bool Ok { get; init; } = true;
    public bool Configured { get; init; }
    public bool Available { get; init; }
    public string Current { get; init; } = "";
    public string Latest { get; init; } = "";
    public string Notes { get; init; } = "";
    public string AssetName { get; init; } = "";
    public string AssetUrl { get; init; } = "";
    public long Size { get; init; }
    public string Sha256 { get; init; } = "";
    public string? Error { get; init; }
}

/// <summary>Checks GitHub Releases for a newer FroggyFin Desktop build and installs it in place.</summary>
internal static class UpdateService
{
    // GitHub "owner/repo" that hosts the FroggyFin Desktop releases.
    public const string Repo = "tazzvon/jellyfin-client";

    private static readonly HttpClient Http = CreateHttp();

    public static string CurrentVersion => (Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 1, 0, 0)).ToString();

    public static bool Configured => !Repo.StartsWith("OWNER/", StringComparison.OrdinalIgnoreCase) && Repo.Contains('/');

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("FroggyFinDesktop/" + CurrentVersion);
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    private static int[] Parts(string v)
    {
        v = (v ?? string.Empty).Trim().TrimStart('v', 'V');
        var cut = v.IndexOfAny(new[] { '-', '+' });
        if (cut >= 0) v = v.Substring(0, cut);
        return v.Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).Concat(new[] { 0, 0, 0, 0 }).Take(4).ToArray();
    }

    private static int CompareVersions(string a, string b)
    {
        var pa = Parts(a);
        var pb = Parts(b);
        for (var i = 0; i < 4; i++)
        {
            if (pa[i] != pb[i]) return pa[i] < pb[i] ? -1 : 1;
        }
        return 0;
    }

    public static async Task<UpdateInfo> CheckAsync(CancellationToken ct)
    {
        if (!Configured) return new UpdateInfo { Configured = false, Current = CurrentVersion };
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repo + "/releases/latest");
            using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                return new UpdateInfo { Configured = true, Current = CurrentVersion, Latest = string.Empty, Available = false };
            if (!resp.IsSuccessStatusCode)
                return new UpdateInfo { Ok = false, Configured = true, Current = CurrentVersion, Error = "GitHub answered HTTP " + (int)resp.StatusCode + "." };
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            var root = doc.RootElement;
            var tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? string.Empty : string.Empty;
            var name = root.TryGetProperty("name", out var nm) ? nm.GetString() ?? string.Empty : string.Empty;
            var notes = root.TryGetProperty("body", out var b) ? b.GetString() ?? string.Empty : string.Empty;
            var latest = tag.Length > 0 ? tag : name;
            var assetName = string.Empty;
            var assetUrl = string.Empty;
            var sha = string.Empty;
            long size = 0;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                JsonElement? pick = null;
                foreach (var prefix in new[] { "FroggyFin-PC-", "FrogFin-PC-" })
                {
                    foreach (var a in assets.EnumerateArray())
                    {
                        var an = a.TryGetProperty("name", out var anEl) ? anEl.GetString() ?? string.Empty : string.Empty;
                        if (an.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && an.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { pick = a; break; }
                    }
                    if (pick.HasValue) break;
                }
                if (pick.HasValue)
                {
                    var a = pick.Value;
                    assetName = a.TryGetProperty("name", out var anEl) ? anEl.GetString() ?? string.Empty : string.Empty;
                    assetUrl = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? string.Empty : string.Empty;
                    size = a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var s) ? s : 0;
                    if (a.TryGetProperty("digest", out var dg))
                    {
                        var dv = dg.GetString() ?? string.Empty;
                        if (dv.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) sha = dv.Substring(7);
                    }
                }
                if (sha.Length == 0)
                {
                    foreach (var a in assets.EnumerateArray())
                    {
                        var an = a.TryGetProperty("name", out var anEl) ? anEl.GetString() ?? string.Empty : string.Empty;
                        if (!an.Equals("sha256.txt", StringComparison.OrdinalIgnoreCase)) continue;
                        var u = a.TryGetProperty("browser_download_url", out var uEl) ? uEl.GetString() ?? string.Empty : string.Empty;
                        if (u.Length > 0)
                        {
                            var txt = await Http.GetStringAsync(u, ct).ConfigureAwait(false);
                            foreach (var line in txt.Split('\n'))
                            {
                                var l = line.Trim();
                                if (l.Length >= 64 && l.StartsWith(assetName, StringComparison.OrdinalIgnoreCase))
                                {
                                    sha = l.Substring(0, 64);
                                    break;
                                }
                            }
                        }
                        break;
                    }
                }
            }
            var newer = CompareVersions(latest, CurrentVersion) > 0;
            if (newer && (assetUrl.Length == 0 || sha.Length != 64))
                return new UpdateInfo { Ok = false, Configured = true, Current = CurrentVersion, Latest = latest, Error = "Release " + latest + " has no matching Windows download." };
            var available = newer && assetUrl.Length > 0 && sha.Length == 64;
            return new UpdateInfo
            {
                Configured = true,
                Current = CurrentVersion,
                Latest = latest,
                Available = available,
                Notes = notes,
                AssetName = assetName,
                AssetUrl = assetUrl,
                Size = size,
                Sha256 = sha,
            };
        }
        catch (Exception ex)
        {
            return new UpdateInfo { Ok = false, Configured = true, Current = CurrentVersion, Error = ex.Message };
        }
    }

    public static async Task InstallAsync(UpdateInfo info, Action<string, int> progress, CancellationToken ct)
    {
        if (!info.Available || info.AssetUrl.Length == 0 || info.Sha256.Length != 64)
            throw new InvalidOperationException("No verified update is available.");
        var baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrogFin", "update");
        if (Directory.Exists(baseDir)) Directory.Delete(baseDir, true);
        Directory.CreateDirectory(baseDir);
        var zipPath = Path.Combine(baseDir, info.AssetName);
        progress("download", 0);
        using (var resp = await Http.GetAsync(info.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("Download failed (HTTP " + (int)resp.StatusCode + ").");
            var total = resp.Content.Headers.ContentLength ?? info.Size;
            await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var dst = File.Create(zipPath);
            var buf = new byte[81920];
            long got = 0;
            var last = -1;
            int n;
            while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                got += n;
                var pct = total > 0 ? (int)(got * 100 / total) : 0;
                if (pct != last)
                {
                    last = pct;
                    progress("download", pct);
                }
            }
        }
        progress("verify", 0);
        string hash;
        using (var hasher = SHA256.Create())
        using (var fs = File.OpenRead(zipPath))
        {
            hash = Convert.ToHexString(hasher.ComputeHash(fs));
        }
        if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Downloaded update failed its SHA-256 check.");
        progress("stage", 0);
        var stage = Path.Combine(baseDir, "stage");
        Directory.CreateDirectory(stage);
        ZipFile.ExtractToDirectory(zipPath, stage, true);
        var stagedNew = File.Exists(Path.Combine(stage, "FroggyFin.exe"));
        var stagedOld = File.Exists(Path.Combine(stage, "FrogFin.exe"));
        if (!stagedNew && !stagedOld)
            throw new InvalidOperationException("The update package is not a FroggyFin build.");
        var newExe = stagedNew ? "FroggyFin.exe" : "FrogFin.exe";
        var oldInstallDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var migrate = stagedNew ? 1 : 0;
        var installDir = migrate == 1
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "FroggyFin")
            : oldInstallDir;
        var exePath = Path.Combine(installDir, newExe);
        var ver = info.Latest.TrimStart('v', 'V');
        var script = Path.Combine(baseDir, "apply.ps1");
        File.WriteAllText(script,
            "param([int]$WaitPid,[string]$Stage,[string]$Dest,[string]$Exe,[string]$OldDest,[int]$Migrate,[string]$Ver)\r\n" +
            "try { Wait-Process -Id $WaitPid -Timeout 60 -ErrorAction SilentlyContinue } catch {}\r\n" +
            "Start-Sleep -Milliseconds 700\r\n" +
            "$rc = Join-Path $env:SystemRoot 'System32\\robocopy.exe'\r\n" +
            "& $rc $Stage $Dest /MIR /NFL /NDL /NJH /NJS /NP | Out-Null\r\n" +
            "if ($Migrate -eq 1) {\r\n" +
            "  $local = $env:LOCALAPPDATA\r\n" +
            "  $od = Join-Path $local 'FrogFin'; $nd = Join-Path $local 'FroggyFin'\r\n" +
            "  if ((Test-Path $od) -and (-not (Test-Path $nd))) { try { Move-Item $od $nd -Force } catch {} }\r\n" +
            "  if ($OldDest -and ($OldDest -ne $Dest) -and (Test-Path $OldDest)) { try { Remove-Item $OldDest -Recurse -Force } catch {} }\r\n" +
            "  $ws = New-Object -ComObject WScript.Shell\r\n" +
            "  foreach ($d in @((Join-Path $env:APPDATA 'Microsoft\\Windows\\Start Menu\\Programs'), [Environment]::GetFolderPath('Desktop'))) {\r\n" +
            "    try { Remove-Item (Join-Path $d 'FrogFin.lnk') -Force -ErrorAction SilentlyContinue } catch {}\r\n" +
            "    try { $l = $ws.CreateShortcut((Join-Path $d 'FroggyFin.lnk')); $l.TargetPath = $Exe; $l.WorkingDirectory = $Dest; $l.IconLocation = ($Exe + ',0'); $l.Description = 'FroggyFin'; $l.Save() } catch {}\r\n" +
            "  }\r\n" +
            "  $k = 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\FroggyFin'\r\n" +
            "  try { Remove-Item 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\FrogFin' -Recurse -Force -ErrorAction SilentlyContinue } catch {}\r\n" +
            "  New-Item $k -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name DisplayName -Value 'FroggyFin' -PropertyType String -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name DisplayVersion -Value $Ver -PropertyType String -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name Publisher -Value 'FroggyFin' -PropertyType String -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name InstallLocation -Value $Dest -PropertyType String -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name DisplayIcon -Value $Exe -PropertyType String -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name UninstallString -Value ('\"' + $Exe + '\" --uninstall') -PropertyType String -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name NoModify -Value 1 -PropertyType DWord -Force | Out-Null\r\n" +
            "  New-ItemProperty -Path $k -Name NoRepair -Value 1 -PropertyType DWord -Force | Out-Null\r\n" +
            "}\r\n" +
            "Start-Process -FilePath $Exe -WorkingDirectory $Dest\r\n" +
            "try { Remove-Item (Split-Path $Stage -Parent) -Recurse -Force -ErrorAction SilentlyContinue } catch {}\r\n");
        progress("apply", 0);
        var psi = new System.Diagnostics.ProcessStartInfo(
            "powershell.exe",
            "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script + "\" -WaitPid " + Environment.ProcessId +
            " -Stage \"" + stage + "\" -Dest \"" + installDir + "\" -Exe \"" + exePath + "\" -OldDest \"" + oldInstallDir + "\" -Migrate " + migrate +
            " -Ver \"" + ver + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        System.Diagnostics.Process.Start(psi);
    }
}
