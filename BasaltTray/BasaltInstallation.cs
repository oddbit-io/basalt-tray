using System.Net;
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
        var host = IPAddress.Loopback.ToString();
        if (document.RootElement.TryGetProperty("server", out var server))
        {
            if (server.TryGetProperty("port", out var portValue))
                port = portValue.GetInt32();
            if (server.TryGetProperty("host", out var hostValue) && hostValue.GetString() is { } configured)
                host = ToClientHost(configured);
        }
        return new UriBuilder(Uri.UriSchemeHttp, host, port).Uri;
    }

    /// <summary>
    /// The host a local client connects to. A server that listens on every interface of an address family
    /// answers at the loopback address of that family.
    /// </summary>
    private static string ToClientHost(string configured)
    {
        if (!IPAddress.TryParse(configured, out var address))
            return configured;
        if (address.Equals(IPAddress.Any))
            return IPAddress.Loopback.ToString();
        if (address.Equals(IPAddress.IPv6Any))
            return IPAddress.IPv6Loopback.ToString();
        return configured;
    }

    private static void RequireFile(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"File '{path}' is missing.", path);
    }
}
