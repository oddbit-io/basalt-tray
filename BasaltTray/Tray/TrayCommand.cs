namespace BasaltTray.Tray;

/// <summary>An item of the tray menu. The values are the menu item ids, where zero stands for no choice.</summary>
public enum TrayCommand : uint
{
    None,
    StartServer,
    StopServer,
    LoadModel,
    UnloadModel,
    OpenPage,
    OpenLog,
    InstallService,
    UninstallService,
    ToggleServiceAutoStart,
    ToggleAutostart,
    CheckForUpdates,
    InstallUpdate,
    About,
    Exit,
}
