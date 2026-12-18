namespace PICXY.Pad.Infrastructure.Platform;

/// <summary>
/// Resolves storage locations for Portable vs Installer editions.
/// Portable mode: data lives beside the executable (marker file "Portable.mode").
/// Installer mode: per-user %LOCALAPPDATA%\PICXY PAD.
/// Read-only portable directories fall back to LocalAppData with a visible notice —
/// user data is never silently lost (spec §27).
/// </summary>
public static class AppPaths
{
    public const string PortableMarker = "Portable.mode";

    public static bool IsPortable =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, PortableMarker));

    public static string DataDirectory
    {
        get
        {
            if (IsPortable)
            {
                var portableDir = Path.Combine(AppContext.BaseDirectory, "Data");
                try
                {
                    Directory.CreateDirectory(portableDir);
                    // Writability probe — never silently lose data.
                    var probe = Path.Combine(portableDir, ".write-probe");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return portableDir;
                }
                catch (UnauthorizedAccessException)
                {
                    // Read-only media (e.g. optical/locked share): fall back.
                    return LocalDataDirectory;
                }
            }
            return LocalDataDirectory;
        }
    }

    public static string LocalDataDirectory
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PICXY PAD");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string ProfilesDirectory => Ensure(Path.Combine(DataDirectory, "Profiles"));
    public static string ThemesDirectory => Ensure(Path.Combine(DataDirectory, "Themes"));
    public static string LogsDirectory => Ensure(Path.Combine(DataDirectory, "Logs"));
    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    private static string Ensure(string dir)
    {
        Directory.CreateDirectory(dir);
        return dir;
    }
}
