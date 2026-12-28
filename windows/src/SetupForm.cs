// SPDX-License-Identifier: GPL-2.0-only
using System.Net.Http;
using System.Net.Security;
using System.Security.Authentication;
using System.Windows.Forms;

namespace Tazzfin;

internal sealed class SetupForm : Form
{
    private readonly TextBox _server = new() { Width = 520, PlaceholderText = "http://192.168.1.50:8096" };
    private readonly CheckBox _httpOk = new() { Text = "I understand this server uses unencrypted HTTP", AutoSize = true };
    private readonly Label _status = new() { AutoSize = false, Height = 52, Width = 520, ForeColor = Color.FromArgb(170, 178, 192) };
    private readonly Button _go = new() { Text = "Test && Continue", Width = 170, Height = 36 };
    private readonly Button _cancel = new() { Text = "Cancel", Width = 100, Height = 36, DialogResult = DialogResult.Cancel };
    public string ServerUrl { get; private set; } = "";

    public SetupForm()
    {
        Text = "FroggyFin Setup";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(14, 17, 22);
        ForeColor = Color.FromArgb(230, 234, 241);
        ClientSize = new Size(600, 348);
        var title = new Label { Text = "Connect to your Jellyfin server", AutoSize = true, Font = new Font("Segoe UI", 16, FontStyle.Bold), Left = 36, Top = 28, ForeColor = Color.FromArgb(230, 234, 241) };
        var hint = new Label { Text = "Enter the Jellyfin server address. When you use an IP address, include the port —\nfor example http://192.168.1.50:8096 (Jellyfin's default port is 8096).\nHTTPS is strongly recommended. Unencrypted HTTP is allowed only after explicit confirmation.", AutoSize = false, Width = 520, Height = 72, Left = 36, Top = 72, ForeColor = Color.FromArgb(170, 178, 192) };
        _server.Left = 36; _server.Top = 152;
        _httpOk.Left = 36; _httpOk.Top = 188; _httpOk.ForeColor = Color.FromArgb(224, 184, 92);
        _status.Left = 36; _status.Top = 220;
        _go.Left = 36; _go.Top = 288; _go.BackColor = Color.FromArgb(53, 201, 180); _go.ForeColor = Color.FromArgb(14, 17, 22); _go.FlatStyle = FlatStyle.Flat;
        _cancel.Left = 456; _cancel.Top = 288; _cancel.FlatStyle = FlatStyle.Flat;
        Controls.AddRange(new Control[] { title, hint, _server, _httpOk, _status, _go, _cancel });
        AcceptButton = _go;
        CancelButton = _cancel;
        _go.Click += async (_, _) => await ValidateAsync();
        Shown += (_, _) => _server.Focus();
    }

    private async Task ValidateAsync()
    {
        _go.Enabled = false;
        try
        {
            var raw = _server.Text.Trim().TrimEnd('/');
            if (raw.Length == 0) { _status.Text = "Enter your Jellyfin server address, for example http://192.168.1.50:8096."; return; }
            if (!raw.Contains("://")) raw = "https://" + raw;
            if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            { _status.Text = "Only http:// and https:// server addresses are supported."; return; }
            if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            { _status.Text = "Enter a server address without credentials, queries, or fragments."; return; }
            if (uri.Scheme == Uri.UriSchemeHttp && !_httpOk.Checked)
            { _status.Text = "Unencrypted HTTP connection. Check the confirmation box to continue, or use https://."; return; }
            var normalized = (uri.GetLeftPart(UriPartial.Authority) + uri.AbsolutePath).TrimEnd('/');
            _status.Text = "Connecting to server...";
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("FroggyFin-Desktop/0.1");
            using var resp = await http.GetAsync(normalized + "/System/Info/Public");
            if (!resp.IsSuccessStatusCode)
            { _status.Text = $"Server replied HTTP {(int)resp.StatusCode}. Check the address and that Jellyfin is running."; return; }
            ServerUrl = normalized;
            DialogResult = DialogResult.OK;
        }
        catch (HttpRequestException ex) when (ex.InnerException is AuthenticationException || (ex.Message.Contains("SSL", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("certificate", StringComparison.OrdinalIgnoreCase)))
        {
            _status.Text = "Certificate error: FroggyFin will not disable certificate verification. Use a valid HTTPS certificate or fix the server's certificate.";
        }
        catch (TaskCanceledException)
        {
            _status.Text = "The server did not respond in time. Check the address and your network.";
        }
        catch (Exception)
        {
            _status.Text = "Could not reach the server. Check the address, and include the port (for example :8096) when using an IP address.";
        }
        finally { _go.Enabled = true; }
    }
}
