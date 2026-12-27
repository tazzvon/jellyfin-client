// SPDX-License-Identifier: GPL-2.0-only
namespace Tazzfin;

internal static class Settings
{
    private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrogFin");
    private static string ServerPath => Path.Combine(Dir, "server.txt");

    public static string Server
    {
        get { try { return File.Exists(ServerPath) ? File.ReadAllText(ServerPath).Trim() : ""; } catch { return ""; } }
        set { Directory.CreateDirectory(Dir); File.WriteAllText(ServerPath, value.Trim()); }
    }

    public static void ResetServer()
    {
        try { if (File.Exists(ServerPath)) File.Delete(ServerPath); } catch { }
    }
}
