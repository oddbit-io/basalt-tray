namespace BasaltTray;

/// <summary>Names and limits of the registered Basalt server service.</summary>
public static class ServiceIdentity
{
    public const string Name = "BasaltServer";
    public const string DisplayName = "Basalt inference server";
    public const string Account = @"NT SERVICE\" + Name;

    /// <summary>How long a stop of the service may take: both Ctrl+C waits of the server and a margin.</summary>
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(90);
}
