using BasaltTray.Cli;

namespace BasaltTray.Setup;

/// <summary>The command line the service is registered with, which stores the Basalt folder.</summary>
public static class ServiceCommandLine
{
    private const string DirectoryMarker = $"{CommandLine.DirectoryOption} \"";

    public static string Format(string executable, string basaltDirectory)
    {
        // The argument parser reads a backslash before a quote as an escape. A doubled backslash keeps the closing quote.
        var tail = basaltDirectory.EndsWith('\\') ? @"\" : "";
        return $"\"{executable}\" {nameof(Command.Service).ToLowerInvariant()} {DirectoryMarker}{basaltDirectory}{tail}\"";
    }

    public static string ReadBasaltDirectory(string commandLine)
    {
        var start = commandLine.IndexOf(DirectoryMarker, StringComparison.Ordinal);
        var end = commandLine.LastIndexOf('"');
        if (start < 0 || end <= start + DirectoryMarker.Length)
            throw new InvalidDataException($"Command line '{commandLine}' of the service is invalid.");
        var directory = commandLine[(start + DirectoryMarker.Length)..end];
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
    }
}
