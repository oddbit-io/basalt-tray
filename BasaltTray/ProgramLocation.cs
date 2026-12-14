namespace BasaltTray;

/// <summary>Where the running program is on disk.</summary>
public static class ProgramLocation
{
    // The Velopack installer keeps the program in this folder of its install root, beside the updater.
    private const string InstalledFolderName = "current";
    private const string UpdaterName = "Update.exe";

    public static string ExecutablePath =>
        Environment.ProcessPath ?? throw new InvalidOperationException("Path of the running program is missing.");

    public static string Directory => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);

    /// <summary>True for a copy that the installer put in place, which is the only kind that updates itself.</summary>
    public static bool IsInstalled =>
        Path.GetFileName(Directory) == InstalledFolderName && File.Exists(Path.Combine(InstallRoot, UpdaterName));

    /// <summary>
    /// The folder whose access rules cover the program. An update replaces the program folder of an installed
    /// copy, and the new folder inherits the rules of the install root.
    /// </summary>
    public static string AccessRoot => IsInstalled ? InstallRoot : Directory;

    private static string InstallRoot =>
        Path.GetDirectoryName(Directory) ?? throw new InvalidOperationException("Parent of the program folder is missing.");
}
