using Microsoft.Win32;

namespace BasaltTray.Setup;

/// <summary>What the registry records about the installed service.</summary>
public static class InstalledService
{
    private const int AutoStartType = 2;
    private static readonly string KeyPath = $@"SYSTEM\CurrentControlSet\Services\{ServiceIdentity.Name}";

    /// <summary>Whether the service starts with Windows. False when the service is absent.</summary>
    public static bool IsAutoStart
    {
        get
        {
            using var key = Registry.LocalMachine.OpenSubKey(KeyPath);
            return key?.GetValue("Start") is AutoStartType;
        }
    }

    /// <summary>The Basalt folder from the service command line, or null when the service is absent.</summary>
    public static string? FindBasaltDirectory()
    {
        using var key = Registry.LocalMachine.OpenSubKey(KeyPath);
        return key?.GetValue("ImagePath") is string commandLine
            ? ServiceCommandLine.ReadBasaltDirectory(commandLine)
            : null;
    }
}
