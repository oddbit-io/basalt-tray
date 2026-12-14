using System.Diagnostics;
using BasaltTray.Cli;
using BasaltTray.Interop;
using BasaltTray.Setup;
using BasaltTray.Updates;
using Velopack;

namespace BasaltTray.Tray;

/// <summary>The notification area icon, its menu and the polling of the server behind them.</summary>
public class TrayApplication : IDisposable
{
    private const uint IconMessage = WindowMessages.Application + 1;
    private const uint WakeMessage = WindowMessages.Application + 2;
    private const uint PollTimerId = 1;
    private const uint UpdateTimerId = 2;
    private const string Title = "Basalt";
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan UpdateCheckInterval = TimeSpan.FromHours(6);

    private readonly string? _requestedDirectory;
    private readonly ServiceManager _services = new();
    private readonly UpdateService _updates = new();
    private readonly uint _taskbarCreatedMessage;
    private readonly NativeWindow _window;
    private readonly WindowSynchronizationContext _context;
    private readonly NotificationIcon _icon;

    private BasaltInstallation? _installation;
    private DateTime _configStamp;
    private ServerClient? _client;
    private ServerSnapshot _snapshot = new() { State = ServerState.Stopped };
    private NativeIcon _image;
    private string _status;
    private string? _reportedError;
    private bool _refreshing;
    private bool _installingUpdate;
    private AboutWindow? _about;

    /// <param name="startService">Start the stopped service right away, as after an update that stopped it.</param>
    public TrayApplication(string? requestedDirectory, bool startService)
    {
        _requestedDirectory = requestedDirectory;
        _taskbarCreatedMessage = NativeWindow.RegisterMessage("TaskbarCreated");
        _window = NativeWindow.CreateHidden(HandleMessage);
        _context = new WindowSynchronizationContext(_window, WakeMessage);
        SynchronizationContext.SetSynchronizationContext(_context);

        _image = TrayIconFactory.Create(_snapshot.State);
        _status = Describe(_snapshot);
        _icon = new NotificationIcon(_window, IconMessage, _image, _status);
        _window.StartTimer(PollTimerId, PollInterval);
        if (startService)
            ResumeService();
        _ = RefreshAsync();
        if (ProgramLocation.IsInstalled)
        {
            _window.StartTimer(UpdateTimerId, UpdateCheckInterval);
            _ = CheckForUpdateInBackgroundAsync();
        }
    }

    private BasaltInstallation Installation =>
        _installation ?? throw new InvalidOperationException("Basalt folder is missing.");

    private ServerClient Client => _client ?? throw new InvalidOperationException("Server address is missing.");

    /// <summary>Serves the icon until the user picks Exit.</summary>
    public void Run() => NativeWindow.RunMessageLoop();

    public void Dispose()
    {
        _about?.Dispose();
        _icon.Dispose();
        _client?.Dispose();
        _window.Dispose();
        GC.SuppressFinalize(this);
    }

    private static string Describe(ServerSnapshot snapshot)
    {
        var text = snapshot.State switch
        {
            ServerState.NotInstalled => "Service is not installed",
            ServerState.Stopped => "Server is stopped",
            ServerState.Starting => "Server is starting",
            ServerState.Stopping => "Server is stopping",
            ServerState.Loading => snapshot.LoadPercent is { } percent ? $"Loading {percent:0}%" : "Loading",
            ServerState.Loaded => "Model is loaded",
            ServerState.Unloaded => "Model is unloaded",
            ServerState.Faulted => $"Error: {snapshot.Error}",
            _ => throw new InvalidOperationException($"State '{snapshot.State}' is unsupported."),
        };
        return snapshot.Model is null ? text : $"{text}: {snapshot.Model}";
    }

    private static void Open(string target)
    {
        using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
    }

    /// <summary>Starts a copy of this program that installs or uninstalls the service and reports the outcome itself.</summary>
    private static void StartSetup(params string[] arguments)
    {
        var start = new ProcessStartInfo(ProgramLocation.ExecutablePath);
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start);
    }

    private void HandleMessage(uint message, UIntPtr wParam, IntPtr lParam)
    {
        if (message == WindowMessages.Timer && wParam == PollTimerId)
            _ = RefreshAsync();
        else if (message == WindowMessages.Timer && wParam == UpdateTimerId)
            _ = CheckForUpdateInBackgroundAsync();
        else if (message == WakeMessage)
            _context.RunPosted();
        else if (message == IconMessage)
            _ = HandleIconInputAsync((uint)lParam);
        else if (message == _taskbarCreatedMessage)
            _icon.Restore();
    }

    private async Task HandleIconInputAsync(uint mouseMessage)
    {
        try
        {
            if (mouseMessage == WindowMessages.RightButtonUp)
            {
                // The menu names this update, and the command installs the same one. Checks that end while the
                // menu is open or the installation runs replace only the available update of the service.
                var offeredUpdate = _updates.Available;
                var command = ChooseCommand(offeredUpdate);
                if (command != TrayCommand.None)
                    await ExecuteAsync(command, offeredUpdate);
            }
            else if (mouseMessage == WindowMessages.LeftButtonDoubleClick && IsAvailable(TrayCommand.OpenPage))
            {
                await ExecuteAsync(TrayCommand.OpenPage, null);
            }
        }
        catch (Exception exception)
        {
            // Every failure of a user command ends as a notification.
            _icon.ShowError(Title, exception.Message);
        }
    }

    private TrayCommand ChooseCommand(UpdateInfo? offeredUpdate)
    {
        using var menu = new PopupMenu();
        menu.AddLabel(_status);
        menu.AddSeparator();
        AddItem(TrayCommand.StartServer, "Start server");
        AddItem(TrayCommand.StopServer, "Stop server");
        AddItem(TrayCommand.LoadModel, "Load model");
        AddItem(TrayCommand.UnloadModel, "Unload model");
        menu.AddSeparator();
        AddItem(TrayCommand.OpenPage, "Open web UI");
        AddItem(TrayCommand.OpenLog, "Open server log");
        menu.AddSeparator();
        if (IsAvailable(TrayCommand.InstallService))
            AddItem(TrayCommand.InstallService, "Install service…");
        else
            AddItem(TrayCommand.UninstallService, "Uninstall service");
        menu.Add((uint)TrayCommand.ToggleServiceAutoStart, "Start server with Windows",
            IsAvailable(TrayCommand.ToggleServiceAutoStart), InstalledService.IsAutoStart);
        menu.Add((uint)TrayCommand.ToggleAutostart, "Start tray at sign-in", isChecked: AutostartSetting.IsEnabled);
        menu.AddSeparator();
        if (offeredUpdate is not null)
            AddItem(TrayCommand.InstallUpdate, $"Update to {UpdateService.VersionOf(offeredUpdate)}");
        else if (ProgramLocation.IsInstalled)
            AddItem(TrayCommand.CheckForUpdates, "Check for updates");
        AddItem(TrayCommand.About, $"About {ProductInfo.Name}");
        AddItem(TrayCommand.Exit, "Exit");
        return (TrayCommand)menu.Show(_window);

        void AddItem(TrayCommand command, string text) => menu.Add((uint)command, text, IsAvailable(command));
    }

    private bool IsAvailable(TrayCommand command)
    {
        var state = _snapshot.State;
        var running = state is ServerState.Loading or ServerState.Loaded or ServerState.Unloaded;
        return command switch
        {
            TrayCommand.StartServer => state == ServerState.Stopped,
            TrayCommand.StopServer => running || state == ServerState.Starting,
            TrayCommand.LoadModel => state == ServerState.Unloaded,
            TrayCommand.UnloadModel => state == ServerState.Loaded,
            TrayCommand.OpenPage => running,
            TrayCommand.OpenLog => _installation is not null && File.Exists(_installation.LogPath),
            TrayCommand.InstallService => state == ServerState.NotInstalled,
            TrayCommand.UninstallService or TrayCommand.ToggleServiceAutoStart => state != ServerState.NotInstalled,
            TrayCommand.InstallUpdate => !_installingUpdate,
            _ => true,
        };
    }

    /// <param name="offeredUpdate">The update the menu offered, which <see cref="TrayCommand.InstallUpdate"/> installs.</param>
    private async Task ExecuteAsync(TrayCommand command, UpdateInfo? offeredUpdate)
    {
        switch (command)
        {
            case TrayCommand.StartServer:
                _services.Start(ServiceIdentity.Name);
                break;
            case TrayCommand.StopServer:
                _services.Stop(ServiceIdentity.Name);
                break;
            case TrayCommand.LoadModel:
                await Client.LoadAsync();
                break;
            case TrayCommand.UnloadModel:
                await Client.UnloadAsync();
                break;
            case TrayCommand.OpenPage:
                Open(Client.Address.ToString());
                break;
            case TrayCommand.OpenLog:
                Open(Installation.LogPath);
                break;
            case TrayCommand.InstallService:
                Install();
                break;
            case TrayCommand.UninstallService:
                StartSetup(nameof(Command.Uninstall));
                break;
            case TrayCommand.ToggleServiceAutoStart:
                StartSetup(InstalledService.IsAutoStart
                    ? [nameof(Command.Configure)]
                    : [nameof(Command.Configure), CommandLine.AutoStartOption]);
                break;
            case TrayCommand.ToggleAutostart:
                AutostartSetting.Set(!AutostartSetting.IsEnabled);
                break;
            case TrayCommand.CheckForUpdates:
                _icon.ShowInformation(Title, await _updates.CheckAsync() is { } found
                    ? $"Version {UpdateService.VersionOf(found)} of {ProductInfo.Name} is available."
                    : $"{ProductInfo.Name} {ProductInfo.Version} is the latest version.");
                break;
            case TrayCommand.InstallUpdate:
                await InstallUpdateAsync(
                    offeredUpdate ?? throw new InvalidOperationException("Offered update is missing."));
                break;
            case TrayCommand.About:
                ShowAbout();
                break;
            case TrayCommand.Exit:
                NativeWindow.QuitMessageLoop();
                break;
            default:
                throw new InvalidOperationException($"Command '{command}' is unsupported.");
        }
    }

    private void Install()
    {
        var directory = _requestedDirectory ?? FolderPicker.Pick(_window, "Basalt folder");
        if (directory is null)
            return;
        var installation = new BasaltInstallation(directory);
        installation.RequireFiles();
        StartSetup(nameof(Command.Install), CommandLine.DirectoryOption, installation.Root);
    }

    private void ShowAbout()
    {
        if (_about is not null)
        {
            _about.Activate();
            return;
        }
        _about = new AboutWindow(_window, _snapshot.State, () => _about = null);
    }

    /// <summary>Starts the service that an update stopped. A failure ends as a notification.</summary>
    private void ResumeService()
    {
        try
        {
            if (InstalledService.FindBasaltDirectory() is not null
                && _services.QueryState(ServiceIdentity.Name) == ServiceState.Stopped)
                _services.Start(ServiceIdentity.Name);
        }
        catch (Exception exception)
        {
            _icon.ShowError(Title, exception.Message);
        }
    }

    /// <summary>The check at start and on the timer. It announces a new version once.</summary>
    private async Task CheckForUpdateInBackgroundAsync()
    {
        var known = _updates.Available is { } before ? UpdateService.VersionOf(before) : null;
        try
        {
            if (await _updates.CheckAsync() is { } found && UpdateService.VersionOf(found) != known)
            {
                _icon.ShowInformation(Title,
                    $"Version {UpdateService.VersionOf(found)} of {ProductInfo.Name} is available.");
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            // A machine without a connection is an expected state. The next check on the timer tries again.
        }
        catch (Exception exception)
        {
            _icon.ShowError(Title, exception.Message);
        }
    }

    /// <summary>
    /// Downloads the update, stops the service, which runs from the program file the update replaces, and
    /// leaves the tray. The updater starts the new tray, which starts the service again.
    /// </summary>
    /// <remarks>The menu item of the installation is disabled while one runs. A failure enables it again.</remarks>
    private async Task InstallUpdateAsync(UpdateInfo update)
    {
        _installingUpdate = true;
        try
        {
            _icon.ShowInformation(Title,
                $"Downloading version {UpdateService.VersionOf(update)} of {ProductInfo.Name}.");
            await _updates.DownloadAsync(update);

            var restartArguments = new List<string>();
            if (_requestedDirectory is not null)
                restartArguments.AddRange([CommandLine.DirectoryOption, _requestedDirectory]);
            var serviceWasRunning = InstalledService.FindBasaltDirectory() is not null
                                    && _services.QueryState(ServiceIdentity.Name) != ServiceState.Stopped;
            if (serviceWasRunning)
            {
                restartArguments.Add(CommandLine.StartServiceOption);
                await Task.Run(() => _services.StopAndWait(ServiceIdentity.Name, ServiceIdentity.StopTimeout));
            }
            try
            {
                await _updates.ApplyAfterExitAsync(update, [.. restartArguments]);
            }
            catch when (serviceWasRunning)
            {
                _services.Start(ServiceIdentity.Name);
                throw;
            }
            NativeWindow.QuitMessageLoop();
        }
        catch
        {
            _installingUpdate = false;
            throw;
        }
    }

    private async Task RefreshAsync()
    {
        if (_refreshing)
            return;
        _refreshing = true;
        try
        {
            Show(await ReadSnapshotAsync());
        }
        catch (Exception exception)
        {
            // The failure becomes the shown state, and the next poll reads the state again.
            Show(new ServerSnapshot { State = ServerState.Faulted, Error = exception.Message });
        }
        finally
        {
            _refreshing = false;
        }
    }

    private async Task<ServerSnapshot> ReadSnapshotAsync()
    {
        var installed = InstalledService.FindBasaltDirectory();
        Follow(installed ?? _requestedDirectory);
        if (installed is null)
            return new ServerSnapshot { State = ServerState.NotInstalled };

        switch (_services.QueryState(ServiceIdentity.Name))
        {
            case ServiceState.Stopped:
                return new ServerSnapshot { State = ServerState.Stopped };
            case ServiceState.StartPending:
                return new ServerSnapshot { State = ServerState.Starting };
            case ServiceState.StopPending:
                return new ServerSnapshot { State = ServerState.Stopping };
        }

        var health = await Client.ReadHealthAsync();
        if (health is null || health.Status == "starting")
            return new ServerSnapshot { State = ServerState.Starting };
        var state = health.Loading ? ServerState.Loading : health.Loaded ? ServerState.Loaded : ServerState.Unloaded;
        return new ServerSnapshot { State = state, Model = health.Model, LoadPercent = health.Percent };
    }

    /// <summary>Points the tray at the Basalt folder and at the server address its configuration holds now.</summary>
    private void Follow(string? directory)
    {
        if (directory is null)
            return;
        if (!string.Equals(directory, _installation?.Root, StringComparison.OrdinalIgnoreCase))
        {
            var installation = new BasaltInstallation(directory);
            installation.RequireFiles();
            _installation = installation;
            _configStamp = default;
        }

        var stamp = File.GetLastWriteTimeUtc(Installation.ConfigPath);
        if (stamp == _configStamp)
            return;
        var address = Installation.ReadServerAddress();
        _configStamp = stamp;
        if (address == _client?.Address)
            return;
        _client?.Dispose();
        _client = new ServerClient(address);
    }

    private void Show(ServerSnapshot snapshot)
    {
        var image = snapshot.State == _snapshot.State ? _image : TrayIconFactory.Create(snapshot.State);
        var status = Describe(snapshot);
        if (!ReferenceEquals(image, _image) || status != _status)
            _icon.Update(image, status);
        _image = image;
        _status = status;
        _snapshot = snapshot;

        if (snapshot.Error == _reportedError)
            return;
        _reportedError = snapshot.Error;
        if (snapshot.Error is { } error)
            _icon.ShowError(Title, error);
    }
}
