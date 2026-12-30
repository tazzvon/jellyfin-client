// SPDX-License-Identifier: GPL-2.0-only
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Tazzfin;

internal sealed class MainForm : Form
{
    private const string LocalOrigin = "http://tazzfin.local/";
    private readonly string _server;
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly string _webDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FroggyFin", "web");
    private NativePlayer? _native;

    public MainForm(string server)
    {
        _server = server;
        Text = "FroggyFin";
        Width = 1280;
        Height = 800;
        MinimumSize = new Size(960, 600);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.Black;
        Controls.Add(_web);
        Load += async (_, _) => await InitAsync();
    }

    private static string VersionStamp => (Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 1)).ToString();

    private void ExtractAssets()
    {
        Directory.CreateDirectory(_webDir);
        var stamp = Path.Combine(_webDir, ".version");
        if (File.Exists(stamp) && File.ReadAllText(stamp).Trim() == VersionStamp && File.Exists(Path.Combine(_webDir, "index.html"))) return;
        foreach (var old in Directory.GetFiles(_webDir)) File.Delete(old);
        foreach (var old in Directory.GetDirectories(_webDir)) Directory.Delete(old, true);
        using var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("Tazzfin.assets.zip");
        if (res == null) throw new InvalidOperationException("Missing embedded web assets.");
        using var zip = new ZipArchive(res, ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var target = Path.GetFullPath(Path.Combine(_webDir, entry.FullName));
            if (!target.StartsWith(_webDir, StringComparison.OrdinalIgnoreCase)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
        File.WriteAllText(stamp, VersionStamp);
    }

    private static readonly object DiagLock = new object();
    private static string DiagFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FroggyFin", "playback.log");
    private static void DiagWrite(string text, bool truncate)
    {
        lock (DiagLock)
        {
            var dir = Path.GetDirectoryName(DiagFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (truncate) File.WriteAllText(DiagFile, text);
            else File.AppendAllText(DiagFile, text);
        }
    }

    private void Post(CoreWebView2 core, object payload)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload);
            void Send()
            {
                try { core.PostWebMessageAsJson(json); } catch { }
            }
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(new Action(Send));
            else Send();
        }
        catch { }
    }

    private async Task InitAsync()
    {
        try
        {
            try { _ = CoreWebView2Environment.GetAvailableBrowserVersionString(); }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(
                    "Microsoft Edge WebView2 Runtime is required but was not found.\n\nInstall it from:\nhttps://developer.microsoft.com/microsoft-edge/webview2/\n\nthen start FroggyFin again.",
                    "FroggyFin", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
                return;
            }
            ExtractAssets();
            var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FroggyFin", "webview2");
            var envOpts = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
            var env = await CoreWebView2Environment.CreateAsync(null, dataDir, envOpts);
            await _web.EnsureCoreWebView2Async(env);
            var core = _web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = true;
            core.AddWebResourceRequestedFilter("http://tazzfin.local/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, e) =>
            {
                try
                {
                    var uri = new Uri(e.Request.Uri);
                    if (!uri.Host.Equals("tazzfin.local", StringComparison.OrdinalIgnoreCase)) return;
                    if (!string.Equals(e.Request.Method, "GET", StringComparison.OrdinalIgnoreCase)) { e.Response = core.Environment.CreateWebResourceResponse(null, 405, "Method Not Allowed", "Content-Type: text/plain"); return; }
                    var rel = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
                    if (string.IsNullOrEmpty(rel)) rel = "index.html";
                    var root = Path.GetFullPath(_webDir) + Path.DirectorySeparatorChar;
                    var target = Path.GetFullPath(Path.Combine(_webDir, rel));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) || rel.Split('/').Any(seg => seg.StartsWith('.')))
                    { e.Response = core.Environment.CreateWebResourceResponse(null, 403, "Forbidden", "Content-Type: text/plain"); return; }
                    if (!File.Exists(target)) { e.Response = core.Environment.CreateWebResourceResponse(null, 404, "Not Found", "Content-Type: text/plain"); return; }
                    var bytes = File.ReadAllBytes(target);
                    var ms = new MemoryStream(bytes, false);
                    var mime = Path.GetExtension(target).ToLowerInvariant() switch
                    {
                        ".html" => "text/html; charset=utf-8",
                        ".js" => "application/javascript; charset=utf-8",
                        ".css" => "text/css; charset=utf-8",
                        ".webmanifest" or ".json" => "application/json; charset=utf-8",
                        ".png" => "image/png",
                        ".svg" => "image/svg+xml",
                        ".ico" => "image/x-icon",
                        _ => "application/octet-stream",
                    };
                    e.Response = core.Environment.CreateWebResourceResponse(ms, 200, "OK", "Content-Type: " + mime + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
                }
                catch
                {
                    try { e.Response = core.Environment.CreateWebResourceResponse(null, 500, "Internal Error", "Content-Type: text/plain"); } catch { }
                }
            };

            var authJson = CredStore.LoadAuth() ?? "null";
            var dev = CredStore.GetDeviceId();
            var inject = "window.__tzHostMode=true;" +
                         "window.__tzHostAuth=" + authJson + ";" +
                         "window.__tzHostDeviceId=" + JsonSerializer.Serialize(dev) + ";" +
                         "window.__tzHostServer=" + JsonSerializer.Serialize(_server) + ";" +
                         "window.__tzHostVersion=" + JsonSerializer.Serialize(UpdateService.CurrentVersion) + ";" +
                         "window.__tzHostUpdate=" + (UpdateService.Configured ? "true" : "false") + ";";
            await core.AddScriptToExecuteOnDocumentCreatedAsync(inject);
            _native = new NativePlayer(p => Post(core, p), UpdateService.CurrentVersion);
            FormClosed += (_, _) => { try { _native?.Dispose(); } catch { } };

            core.NavigationStarting += (_, e) =>
            {
                if (!e.Uri.StartsWith(LocalOrigin, StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
            };
            core.NewWindowRequested += (_, e) => { e.Handled = true; };
            core.DownloadStarting += (_, e) => { e.Cancel = true; };
            core.WebMessageReceived += (_, e) =>
            {
                try
                {
                    using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                    if (!doc.RootElement.TryGetProperty("type", out var typeEl)) return;
                    var type = typeEl.GetString();
                    if (type == "saveAuth" && doc.RootElement.TryGetProperty("auth", out var authEl))
                    {
                        CredStore.SaveAuth(authEl.GetRawText());
                    }
                    else if (type == "clearAuth")
                    {
                        CredStore.ClearAuth();
                    }
                    else if (type == "saveServer" && doc.RootElement.TryGetProperty("server", out var srvEl))
                    {
                        var s = srvEl.GetString();
                        if (!string.IsNullOrWhiteSpace(s) && (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
                            Settings.Server = s;
                    }
                    else if (type == "copyText" && doc.RootElement.TryGetProperty("text", out var txtEl))
                    {
                        try { Clipboard.SetText(txtEl.GetString() ?? ""); } catch { }
                    }
                    else if (type == "diagAppend" && doc.RootElement.TryGetProperty("line", out var dline))
                    {
                        try { DiagWrite((dline.GetString() ?? "") + Environment.NewLine, false); } catch { }
                    }
                    else if (type == "diagClear")
                    {
                        try { DiagWrite("", true); } catch { }
                    }
                    else if (type == "diagExport")
                    {
                        try
                        {
                            var txt = doc.RootElement.TryGetProperty("text", out var dtx) ? (dtx.GetString() ?? "") : "";
                            var dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                            if (!Directory.Exists(dl)) dl = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                            if (string.IsNullOrEmpty(dl) || !Directory.Exists(dl)) dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FroggyFin");
                            Directory.CreateDirectory(dl);
                            var fp = Path.Combine(dl, "froggyfin-playback.log");
                            File.WriteAllText(fp, txt);
                            Post(core, new { type = "diagSaved", path = fp });
                        }
                        catch { }
                    }
                    else if (type == "nativeProbe")
                    {
                        Post(core, new { type = "nativeInfo", available = _native?.Available ?? false, error = (_native?.Available ?? false) ? null : "mpv.exe is missing from the FroggyFin folder" });
                    }
                    else if (type == "nativePlay" && _native != null)
                    {
                        _native.Start(doc.RootElement);
                    }
                    else if (type == "nativeCmd" && _native != null && doc.RootElement.TryGetProperty("cmd", out var nc))
                    {
                        _native.Command(nc.GetString() ?? "", doc.RootElement);
                    }
                    else if (type == "updateCheck")
                    {
                        _ = Task.Run(async () =>
                        {
                            var info = await UpdateService.CheckAsync(CancellationToken.None).ConfigureAwait(false);
                            Post(core, new
                            {
                                type = "updateInfo",
                                ok = info.Ok,
                                configured = info.Configured,
                                available = info.Available,
                                current = info.Current,
                                latest = info.Latest,
                                notes = info.Notes,
                                assetName = info.AssetName,
                                size = info.Size,
                                error = info.Error,
                            });
                        });
                    }
                    else if (type == "updateInstall")
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                var info = await UpdateService.CheckAsync(CancellationToken.None).ConfigureAwait(false);
                                if (!info.Available)
                                {
                                    Post(core, new { type = "updateError", error = "No verified update is available." });
                                    return;
                                }
                                await UpdateService.InstallAsync(info, (phase, pct) => Post(core, new { type = "updateProgress", phase, pct }), CancellationToken.None).ConfigureAwait(false);
                                Post(core, new { type = "updateRestart" });
                                await Task.Delay(1200).ConfigureAwait(false);
                                BeginInvoke(new Action(Close));
                            }
                            catch (Exception ex)
                            {
                                Post(core, new { type = "updateError", error = ex.Message });
                            }
                        });
                    }
                }
                catch { }
            };
            _web.Source = new Uri(LocalOrigin + "index.html");
        }
        catch (Exception)
        {
            MessageBox.Show("FroggyFin could not start its display component. Make sure WebView2 Runtime is installed and try again.", "FroggyFin", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }
}
