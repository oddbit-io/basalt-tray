namespace BasaltTray.Tray;

/// <summary>What the tray shows at one moment.</summary>
public class ServerSnapshot
{
    public required ServerState State { get; init; }

    public string? Model { get; init; }

    public double? LoadPercent { get; init; }

    /// <summary>The message of the failure behind <see cref="ServerState.Faulted"/>.</summary>
    public string? Error { get; init; }
}
