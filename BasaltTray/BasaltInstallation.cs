using System.Text.Json;

namespace BasaltTray;

/// <summary>An unpacked Basalt folder: its executable, configuration, Python environment and server address.</summary>
public class BasaltInstallation
{
    private const int DefaultPort = 8080;
    private const string ConfigName = "basalt_config.json";

    public BasaltInstallation(string directory) =>
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));

    public string Root { get; }

    public string ExecutablePath => Path.Combine(Root, "bin", "basalt.exe");

    public string ConfigPath => Path.Combine(Root, ConfigName);

    public string LogPath => Path.Combine(Root, "basalt-service.log");

    public string? VenvPythonPath
    {
        get
        {
            var path = Path.Combine(Root, ".venv", "Scripts", "python.exe");
            return File.Exists(path) ? path : null;
        }
    }

    /// <summary>The Python installation the virtual environment runs on, read from <c>pyvenv.cfg</c>.</summary>
    public string? PythonHome
    {
        get
        {
            var path = Path.Combine(Root, ".venv", "pyvenv.cfg");
            if (!File.Exists(path))
                return null;
            foreach (var line in File.ReadLines(path))
            {
                var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2 && parts[0] == "home")
                    return parts[1];
            }
            return null;
        }
    }

    /// <summary>Throws when the folder lacks the files a server run needs.</summary>
    public void RequireFiles()
    {
        RequireFile(ExecutablePath);
        RequireFile(ConfigPath);
    }

    /// <summary>The address a local client uses, built from the <c>server</c> section of the configuration.</summary>
    public Uri ReadServerAddress()
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var document = JsonDocument.Parse(File.ReadAllText(ConfigPath), options);
        var port = DefaultPort;
        var host = "127.0.0.1";
        if (document.RootElement.TryGetProperty("server", out var server))
        {
            if (server.TryGetProperty("port", out var portValue))
                port = portValue.GetInt32();
            if (server.TryGetProperty("host", out var hostValue) && hostValue.GetString() is { } configured
                && configured is not ("0.0.0.0" or "::"))
                host = configured;
        }
        return new UriBuilder(Uri.UriSchemeHttp, host, port).Uri;
    }

    private static void RequireFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"File '{path}' is missing.", path);
    }
}
