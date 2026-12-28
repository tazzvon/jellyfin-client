// SPDX-License-Identifier: GPL-2.0-only
using System.Windows.Forms;

namespace Tazzfin;

internal static class Program
{
    // One-time move of the saved server/credentials/webview data from the old Tazzfin folder.
    private static void MigrateLegacyData()
    {
        try
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var newDir = Path.Combine(root, "FroggyFin");
            foreach (var legacy in new[] { "Tazzfin", "FrogFin" })
            {
                var oldDir = Path.Combine(root, legacy);
                if (Directory.Exists(oldDir) && !Directory.Exists(newDir)) Directory.Move(oldDir, newDir);
            }
        }
        catch { }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        MigrateLegacyData();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, _) => MessageBox.Show("FroggyFin encountered an unexpected error. No data was sent anywhere.", "FroggyFin", MessageBoxButtons.OK, MessageBoxIcon.Error);
        try
        {
            if (args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase)))
            {
                Installer.Uninstall();
                return;
            }
            if (args.Any(a => string.Equals(a, "--reset", StringComparison.OrdinalIgnoreCase)))
            {
                CredStore.ClearAll();
                Settings.ResetServer();
            }
            // Started from an extracted folder, release zip or browser download: offer a proper per-user install.
            if (!args.Any(a => string.Equals(a, "--portable", StringComparison.OrdinalIgnoreCase)) && !Installer.IsInInstallDir)
            {
                if (!Installer.OfferInstall()) return;
            }
            var server = Settings.Server;
            if (string.IsNullOrWhiteSpace(server))
            {
                using var setup = new SetupForm();
                if (setup.ShowDialog() != DialogResult.OK) return;
                server = setup.ServerUrl;
                Settings.Server = server;
            }
            Application.Run(new MainForm(server));
        }
        catch (Exception)
        {
            MessageBox.Show("FroggyFin could not start. Try running FroggyFin.exe --reset and signing in again. No data was sent anywhere.", "FroggyFin", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
