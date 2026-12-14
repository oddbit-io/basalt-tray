namespace BasaltTray.Cli;

public enum Command
{
    Tray,
    Install,
    Uninstall,

    /// <summary>Sets whether the installed service starts with Windows.</summary>
    Configure,
    Service,

    /// <summary>Shows the About window alone.</summary>
    About,
}
