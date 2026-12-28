// SPDX-License-Identifier: GPL-2.0-only
using System.Security.Cryptography;
using System.Text;

namespace Tazzfin;

internal static class CredStore
{
    private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FroggyFin");
    private static string AuthPath => Path.Combine(Dir, "auth.dat");
    private static string DevicePath => Path.Combine(Dir, "device.dat");

    private static byte[] Protect(byte[] data) => ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
    private static byte[] Unprotect(byte[] data) => ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);

    public static string? LoadAuth()
    {
        try
        {
            if (!File.Exists(AuthPath)) return null;
            var json = Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(AuthPath)));
            return string.IsNullOrWhiteSpace(json) || json == "null" ? null : json;
        }
        catch { return null; }
    }

    public static void SaveAuth(string json)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllBytes(AuthPath, Protect(Encoding.UTF8.GetBytes(json)));
    }

    public static void ClearAuth()
    {
        try { if (File.Exists(AuthPath)) File.Delete(AuthPath); } catch { }
    }

    public static string GetDeviceId()
    {
        try
        {
            if (File.Exists(DevicePath))
            {
                var id = Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(DevicePath)));
                if (!string.IsNullOrWhiteSpace(id)) return id;
            }
        }
        catch { }
        var fresh = "frogfin-pc-" + Guid.NewGuid().ToString("D");
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(DevicePath, Protect(Encoding.UTF8.GetBytes(fresh)));
        }
        catch { }
        return fresh;
    }

    public static void ClearAll()
    {
        ClearAuth();
        try { if (File.Exists(DevicePath)) File.Delete(DevicePath); } catch { }
    }
}
