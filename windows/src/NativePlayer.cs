// SPDX-License-Identifier: GPL-2.0-only
// Native mpv playback for the FroggyFin Windows host. mpv.exe is bundled in the mpv\ folder
// next to FrogFin.exe (see README-PC.txt for its license / source offer). Playback is driven
// over mpv's named-pipe JSON IPC; position, pause and end events are posted to the web UI.
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Tazzfin;

internal sealed class NativePlayer : IDisposable
{
    private readonly Action<object> _post;
    private readonly string _version;
    private readonly string? _mpv;
    private Process? _proc;
    private NamedPipeClientStream? _pipe;
    private StreamWriter? _wr;
    private string _stderr = "";
    private string _stdout = "";
    private CancellationTokenSource? _cts;
    private volatile bool _stopping;
    private bool _ended;
    private double _lastPos;
    private string _pipeName = "";
    private int _attempt;
    private bool _ipcConnected;
    private string _pUrl = "";
    private string _pTitle = "FroggyFin";
    private string _pSub = "";
    private double _pStart;
    private int _pOrd;
    private static readonly string[][] LaunchVariants =
    {
        Array.Empty<string>(),
        new[] { "--vo=gpu" },
        new[] { "--vo=gpu", "--d3d11-flip=no" },
        new[] { "--vo=gpu", "--gpu-api=d3d11" },
    };

    public NativePlayer(Action<object> post, string version)
    {
        _post = post;
        _version = version;
        _mpv = FindMpv();
    }

    public bool Available => _mpv != null;

    private static string? FindMpv()
    {
        foreach (var cand in new[]
                 {
                     Path.Combine(AppContext.BaseDirectory, "mpv", "mpv.exe"),
                     Path.Combine(AppContext.BaseDirectory, "mpv.exe"),
                 })
            if (File.Exists(cand)) return cand;
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var d in path.Split(';'))
        {
            try
            {
                var dir = d.Trim();
                if (dir.Length == 0) continue;
                var p = Path.Combine(dir, "mpv.exe");
                if (File.Exists(p)) return p;
            }
            catch { }
        }
        return null;
    }

    private void SendEv(string ev, string? error = null)
    {
        var d = new Dictionary<string, object?> { ["type"] = "nativeEvent", ["ev"] = ev };
        if (error != null) d["error"] = error;
        try { _post(d); } catch { }
    }

    private static string? Str(JsonElement p, string name) =>
        p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public void Start(JsonElement p)
    {
        StopInternal(true);
        if (_mpv == null)
        {
            SendEv("error", "mpv.exe is missing from the FroggyFin folder");
            return;
        }
        _stopping = false;
        _ended = false;
        _lastPos = 0;
        _attempt = 0;
        _pUrl = Str(p, "url") ?? "";
        _pTitle = Str(p, "title") ?? "FroggyFin";
        _pSub = Str(p, "subUrl") ?? "";
        _pStart = p.TryGetProperty("start", out var st) && st.ValueKind == JsonValueKind.Number ? st.GetDouble() : 0;
        _pOrd = p.TryGetProperty("ord", out var ord) && ord.ValueKind == JsonValueKind.Number ? ord.GetInt32() : 0;
        Launch();
    }

    private void Launch()
    {
        if (_mpv == null) { SendEv("error", "mpv.exe is missing from the FroggyFin folder"); return; }
        try { _cts?.Cancel(); } catch { }
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _pipeName = "frogfin-mpv-" + Environment.ProcessId + "-" + DateTime.UtcNow.Ticks;
        _ipcConnected = false;
        _ended = false;
        lock (this) { _stderr = ""; _stdout = ""; }
        var logPath = Path.Combine(Path.GetTempPath(), "froggyfin-mpv.log");
        var args = new List<string>
        {
            "--no-config", "--force-window=yes", "--fullscreen", "--keep-open=no",
            "--input-ipc-server=" + @"\\.\pipe\" + _pipeName,
            "--log-file=" + logPath,
        };
        if (_attempt >= 0 && _attempt < LaunchVariants.Length)
            foreach (var extra in LaunchVariants[_attempt]) args.Add(extra);
        void AddOpt(string name, string? val)
        {
            if (!string.IsNullOrEmpty(val)) args.Add(name + "=" + val!);   // mpv requires --option=value on the command line
        }
        AddOpt("--title", _pTitle);
        AddOpt("--user-agent", "FroggyFin/" + _version);
        if (_pStart > 1) AddOpt("--start", _pStart.ToString("0.###", CultureInfo.InvariantCulture));
        if (_pOrd > 0) AddOpt("--aid", _pOrd.ToString(CultureInfo.InvariantCulture));
        AddOpt("--sub-file", _pSub);
        args.Add(_pUrl);

        var psi = new ProcessStartInfo { FileName = _mpv, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        try
        {
            var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _proc = proc;
            proc.ErrorDataReceived += (_, e) => { if (e.Data != null) { lock (this) _stderr = (_stderr + "\n" + e.Data); if (_stderr.Length > 8000) _stderr = _stderr.Substring(_stderr.Length - 4000); } };
            proc.OutputDataReceived += (_, e) => { if (e.Data != null) { lock (this) _stdout = (_stdout + "\n" + e.Data); if (_stdout.Length > 8000) _stdout = _stdout.Substring(_stdout.Length - 4000); } };
            proc.Exited += OnExited;
            proc.Start();
            proc.BeginErrorReadLine();
            proc.BeginOutputReadLine();
        }
        catch (Exception ex)
        {
            SendEv("error", ex.Message);
            return;
        }
        _ = Task.Run(() => IpcLoop(ct), ct);
    }

    private void OnExited(object? sender, EventArgs e)
    {
        if (!ReferenceEquals(sender, _proc)) return;
        int code = 0;
        try { code = _proc?.ExitCode ?? 0; } catch { }
        var stopping = _stopping;
        ClosePipe();
        if (stopping) { SendEv("stopped"); return; }
        if (code != 0 && !_ipcConnected && _attempt + 1 < LaunchVariants.Length)
        {
            _attempt++;
            Launch();
            return;
        }
        if (!_ended)
        {
            _ended = true;
            if (code == 0) SendEv("eof");
            else
            {
                string tail; lock (this) tail = (_stderr + "\n" + _stdout).Trim();
                var lines = tail.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                try
                {
                    var lg = Path.Combine(Path.GetTempPath(), "froggyfin-mpv.log");
                    if (File.Exists(lg))
                    {
                        var failCopy = Path.Combine(Path.GetTempPath(), "froggyfin-mpv-fail.log");
                        try { File.Copy(lg, failCopy, true); } catch { }
                        lines.AddRange(File.ReadAllLines(lg).Select(l => l.Trim()).Where(l => l.Length > 0));
                    }
                }
                catch { }
                // Prefer the actual error line over mpv's generic trailing "Exiting... (Fatal error)"
                var meaningful = lines.Where(l => !l.Contains("Exiting...", StringComparison.OrdinalIgnoreCase)).ToList();
                var last = meaningful.LastOrDefault(l =>
                    l.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    l.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    l.IndexOf("could not", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    l.IndexOf("cannot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    l.IndexOf("invalid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    l.IndexOf("unable", StringComparison.OrdinalIgnoreCase) >= 0)
                    ?? meaningful.LastOrDefault() ?? lines.LastOrDefault() ?? "";
                last = last.Trim();
                if (last.Length > 200) last = last.Substring(0, 200);
                SendEv("error", "mpv exited " + code + (last.Length > 0 ? " - " + last : ""));
            }
        }
    }

    private async Task IpcLoop(CancellationToken ct)
    {
        try
        {
            NamedPipeClientStream? cl = null;
            for (int i = 0; i < 80 && !ct.IsCancellationRequested; i++)
            {
                NamedPipeClientStream c;
                try { c = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous); }
                catch { break; }
                try
                {
                    await c.ConnectAsync(250, ct).ConfigureAwait(false);
                    cl = c;
                    break;
                }
                catch { try { c.Dispose(); } catch { } }
                try { await Task.Delay(120, ct).ConfigureAwait(false); } catch { break; }
            }
            if (cl == null || ct.IsCancellationRequested) { try { cl?.Dispose(); } catch { } return; }
            lock (this) { _pipe = cl; _ipcConnected = true; }
            using var ctr = ct.Register(() => { try { cl.Dispose(); } catch { } });
            var rd = new StreamReader(cl, Encoding.UTF8, false, 8192, true);
            var wr = new StreamWriter(cl, new UTF8Encoding(false)) { AutoFlush = true };
            lock (this) { _wr = wr; }
            wr.WriteLine("{\"command\":[\"observe_property\",1,\"time-pos\"]}");
            wr.WriteLine("{\"command\":[\"observe_property\",2,\"duration\"]}");
            wr.WriteLine("{\"command\":[\"observe_property\",3,\"pause\"]}");
            wr.WriteLine("{\"command\":[\"observe_property\",4,\"eof-reached\"]}");
            SendEv("started");
            while (!ct.IsCancellationRequested)
            {
                var line = await rd.ReadLineAsync(ct).ConfigureAwait(false);
                if (line == null) break;
                HandleLine(line);
            }
        }
        catch { }
    }

    private void HandleLine(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (!root.TryGetProperty("event", out var evEl)) return;
            var ev = evEl.GetString();
            if (ev == "property-change" && root.TryGetProperty("name", out var nm))
            {
                var name = nm.GetString();
                if (name == "pause" && root.TryGetProperty("data", out var pd))
                    SendEv(pd.ValueKind == JsonValueKind.True ? "paused" : "resumed");
                else if (name == "time-pos" && root.TryGetProperty("data", out var td) && td.ValueKind == JsonValueKind.Number)
                {
                    var pos = td.GetDouble();
                    if (Math.Abs(pos - _lastPos) >= 0.4)
                    {
                        _lastPos = pos;
                        _post(new Dictionary<string, object?> { ["type"] = "nativeEvent", ["ev"] = "pos", ["pos"] = pos });
                    }
                }
                else if (name == "eof-reached" && root.TryGetProperty("data", out var ed) && ed.ValueKind == JsonValueKind.True)
                    EndOnce();
            }
            else if (ev == "end-file" && root.TryGetProperty("reason", out var rs) && rs.GetString() == "eof")
                EndOnce();
        }
        catch { }
    }

    private void EndOnce()
    {
        if (_ended) return;
        _ended = true;
        SendEv("eof");
    }

    private void WriteCmd(string json)
    {
        StreamWriter? wr;
        lock (this) wr = _wr;
        if (wr == null) return;
        try { wr.WriteLine(json); } catch { }
    }

    public void Command(string cmd, JsonElement msg)
    {
        switch (cmd)
        {
            case "pause": WriteCmd("{\"command\":[\"set_property\",\"pause\",true]}"); break;
            case "resume": WriteCmd("{\"command\":[\"set_property\",\"pause\",false]}"); break;
            case "toggle": WriteCmd("{\"command\":[\"cycle\",\"pause\"]}"); break;
            case "seek":
                var v = msg.TryGetProperty("value", out var ve) && ve.ValueKind == JsonValueKind.Number ? ve.GetDouble() : 0;
                WriteCmd("{\"command\":[\"seek\"," + v.ToString("0.###", CultureInfo.InvariantCulture) + ",\"absolute\"]}");
                break;
            case "audioNext": WriteCmd("{\"command\":[\"cycle\",\"audio\"]}"); break;
            case "subNext": WriteCmd("{\"command\":[\"cycle\",\"sub\"]}"); break;
            case "volume":
                var vol = msg.TryGetProperty("value", out var vo) && vo.ValueKind == JsonValueKind.Number ? vo.GetDouble() : 100;
                WriteCmd("{\"command\":[\"set_property\",\"volume\"," + vol.ToString("0.###", CultureInfo.InvariantCulture) + "]}");
                break;
            case "stop": StopInternal(false); break;
        }
    }

    private void ClosePipe()
    {
        lock (this)
        {
            try { _wr?.Dispose(); } catch { }
            try { _pipe?.Dispose(); } catch { }
            _wr = null;
            _pipe = null;
        }
    }

    public void StopInternal(bool silent)
    {
        _stopping = true;
        try { _cts?.Cancel(); } catch { }
        ClosePipe();
        try
        {
            if (_proc != null && !_proc.HasExited) _proc.Kill(true);
        }
        catch { }
        _proc = null;
        if (!silent) SendEv("stopped");
    }

    public void Dispose()
    {
        StopInternal(true);
        try { _cts?.Dispose(); } catch { }
    }
}
