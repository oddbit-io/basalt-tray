namespace BasaltTray.Tray;

public enum ServerState
{
    NotInstalled,
    Stopped,
    Starting,
    Stopping,
    Loading,
    Loaded,
    Unloaded,

    /// <summary>The state could not be read.</summary>
    Faulted,
}
