// SPDX-License-Identifier: GPL-2.0-only
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Tazzfin;

/// <summary>Per-user install / uninstall support so running FrogFin.exe directly installs it properly.</summary>
internal static class Installer
{
    public static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "FroggyFin");
    private static string ExePath => Path.Combine(InstallDir, "FroggyFin.exe");
    private static string SourceDir => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    public static bool IsInInstallDir => string.Equals(Path.GetFullPath(SourceDir), Path.GetFullPath(InstallDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    public static string Version => (Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 1)).ToString(3);

    /// <summary>Offer to install when started from an extracted folder. Returns true to keep running this copy.</summary>
    public static bool OfferInstall()
    {
        if (File.Exists(Path.Combine(SourceDir, ".portable"))) return true;   // already chose portable mode for this folder
        using var dlg = new InstallForm();
        var res = dlg.ShowDialog();
        if (res == DialogResult.Cancel) return false;      // window closed
        if (res != DialogResult.Yes)
        {
            try { File.WriteAllText(Path.Combine(SourceDir, ".portable"), "1"); } catch { }
            return true;                                    // "Run without installing"
        }
        try
        {
            KillOtherInstances();
            Install();
            return false;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not install FroggyFin: " + ex.Message + "\n\nYou can keep using it from this folder, or close FroggyFin and run install.cmd.", "FroggyFin Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return true;
        }
    }

    public static void Install()
    {
        Directory.CreateDirectory(InstallDir);
        foreach (var dir in Directory.GetDirectories(SourceDir, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(InstallDir, Path.GetRelativePath(SourceDir, dir)));
        foreach (var file in Directory.GetFiles(SourceDir, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(SourceDir, file);
            if (rel.Equals(".portable", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(file, Path.Combine(InstallDir, rel), true);
        }
        CreateShortcuts();
        WriteUninstallEntry();
        CleanupLegacyName();
        try { Process.Start(new ProcessStartInfo(ExePath) { UseShellExecute = true, WorkingDirectory = InstallDir }); } catch { }
    }

    public static void Uninstall()
    {
        var res = MessageBox.Show("Uninstall FroggyFin?\n\nThis removes the app, its Start Menu and Desktop shortcuts, the Installed apps entry, and saved sign-in data for this Windows account.",
            "Uninstall FroggyFin", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (res != DialogResult.Yes) return;
        KillOtherInstances();
        RemoveShortcuts("FroggyFin.lnk");
        RemoveShortcuts("FrogFin.lnk");
        RemoveShortcuts("Tazzfin.lnk");
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FroggyFin", false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FrogFin", false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Tazzfin", false); } catch { }
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        try { if (Directory.Exists(Path.Combine(local, "FroggyFin"))) Directory.Delete(Path.Combine(local, "FroggyFin"), true); } catch { }
        try
        {
            var dir = InstallDir;
            if (IsInInstallDir && Directory.Exists(dir))
            {
                var psi = new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + dir + "\"")
                { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetTempPath() };
                Process.Start(psi);
            }
            else if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
        catch { }
        MessageBox.Show("FroggyFin has been uninstalled.", "FroggyFin", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static void KillOtherInstances()
    {
        foreach (var p in Process.GetProcessesByName("FrogFin").Concat(Process.GetProcessesByName("FroggyFin")))
        {
            if (p.Id == Environment.ProcessId) continue;
            try { p.CloseMainWindow(); } catch { }
        }
        Thread.Sleep(600);
        foreach (var p in Process.GetProcessesByName("FrogFin").Concat(Process.GetProcessesByName("FroggyFin")))
        {
            if (p.Id == Environment.ProcessId) continue;
            try { if (!p.WaitForExit(1200)) p.Kill(); } catch { }
        }
    }

    private static void CreateShortcuts()
    {
        var wt = Type.GetTypeFromProgID("WScript.Shell");
        if (wt == null) return;
        dynamic ws = Activator.CreateInstance(wt)!;
        var dirs = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Start Menu", "Programs"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        foreach (var d in dirs)
        {
            if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
            try { var old = Path.Combine(d, "FrogFin.lnk"); if (File.Exists(old)) File.Delete(old); } catch { }
            dynamic lnk = ws.CreateShortcut(Path.Combine(d, "FroggyFin.lnk"));
            lnk.TargetPath = ExePath;
            lnk.WorkingDirectory = InstallDir;
            lnk.IconLocation = ExePath + ",0";
            lnk.Description = "FroggyFin";
            lnk.Save();
        }
    }

    private static void RemoveShortcuts(string name)
    {
        var dirs = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Start Menu", "Programs"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        foreach (var d in dirs)
        {
            try { if (!string.IsNullOrEmpty(d)) { var f = Path.Combine(d, name); if (File.Exists(f)) File.Delete(f); } } catch { }
        }
    }

    private static void WriteUninstallEntry()
    {
        long kb = 0;
        try { foreach (var f in Directory.GetFiles(InstallDir, "*", SearchOption.AllDirectories)) kb += new FileInfo(f).Length / 1024; } catch { }
        var uninstall = "\"" + ExePath + "\" --uninstall";
        using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FroggyFin");
        if (k == null) return;
        k.SetValue("DisplayName", "FroggyFin", RegistryValueKind.String);
        k.SetValue("DisplayVersion", Version, RegistryValueKind.String);
        k.SetValue("Publisher", "FroggyFin", RegistryValueKind.String);
        k.SetValue("InstallLocation", InstallDir, RegistryValueKind.String);
        k.SetValue("DisplayIcon", ExePath + ",0", RegistryValueKind.String);
        k.SetValue("UninstallString", uninstall, RegistryValueKind.String);
        k.SetValue("QuietUninstallString", uninstall, RegistryValueKind.String);
        k.SetValue("EstimatedSize", (int)Math.Min(kb, int.MaxValue), RegistryValueKind.DWord);
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
        k.SetValue("SystemComponent", 0, RegistryValueKind.DWord);
    }

    private static void CleanupLegacyName()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        RemoveShortcuts("Tazzfin.lnk");
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Tazzfin", false); } catch { }
        try { var old = Path.Combine(local, "Programs", "Tazzfin"); if (Directory.Exists(old)) Directory.Delete(old, true); } catch { }
        RemoveShortcuts("FrogFin.lnk");
        try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FrogFin", false); } catch { }
        try { var oldDir = Path.Combine(local, "Programs", "FrogFin"); if (Directory.Exists(oldDir) && !string.Equals(Path.GetFullPath(oldDir), Path.GetFullPath(InstallDir), StringComparison.OrdinalIgnoreCase)) Directory.Delete(oldDir, true); } catch { }
        try
        {
            var oldData = Path.Combine(local, "Tazzfin");
            var newData = Path.Combine(local, "FroggyFin");
            foreach (var legacy in new[] { "Tazzfin", "FrogFin" })
            {
                try { var od = Path.Combine(local, legacy); if (Directory.Exists(od) && !Directory.Exists(newData)) Directory.Move(od, newData); } catch { }
            }
            if (Directory.Exists(oldData) && !Directory.Exists(newData)) Directory.Move(oldData, newData);
        }
        catch { }
    }
}

/// <summary>Small dark prompt shown when FrogFin.exe is started from an extracted folder.</summary>
internal sealed class InstallForm : Form
{
    public InstallForm()
    {
        Text = "FroggyFin Setup";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(14, 17, 22);
        ForeColor = Color.FromArgb(230, 234, 241);
        ClientSize = new Size(520, 290);

        var title = new Label
        {
            Text = "Install FroggyFin?",
            AutoSize = true,
            Font = new Font("Segoe UI", 15, FontStyle.Bold),
            Left = 28, Top = 24,
            ForeColor = Color.FromArgb(230, 234, 241)
        };
        var body = new Label
        {
            Text = "FroggyFin is running from this folder. Install it for your Windows account to add:\r\n\r\n" +
                   "  \u2022  FroggyFin to the Start Menu and Desktop\r\n" +
                   "  \u2022  FroggyFin to Settings > Apps (Add or Remove Programs)\r\n\r\n" +
                   "Installs to:\r\n  " + Installer.InstallDir + "\r\n" +
                   "No administrator rights needed. Your saved server and sign-in carry over.",
            AutoSize = false, Width = 464, Height = 150,
            Left = 28, Top = 66,
            ForeColor = Color.FromArgb(170, 178, 192)
        };
        var install = new Button
        {
            Text = "Install", Width = 130, Height = 36, Left = 28, Top = 230,
            BackColor = Color.FromArgb(53, 201, 180), ForeColor = Color.FromArgb(14, 17, 22),
            FlatStyle = FlatStyle.Flat
        };
        install.DialogResult = DialogResult.Yes;
        var once = new Button { Text = "Run without installing", Width = 200, Height = 36, Left = 292, Top = 230, FlatStyle = FlatStyle.Flat };
        once.DialogResult = DialogResult.No;
        Controls.AddRange(new Control[] { title, body, install, once });
        AcceptButton = install;
    }
}
