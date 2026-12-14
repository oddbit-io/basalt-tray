using System.ComponentModel;
using System.Security.Principal;
using BasaltTray.Cli;
using BasaltTray.Interop;
using BasaltTray.Service;
using BasaltTray.Setup;
using BasaltTray.Tray;
using Velopack;

namespace BasaltTray;

public static class Program
{
    private const string Title = "Basalt";
    private const string TrayMutexName = @"Local\BasaltTray";
    private const string InstallMutexName = @"Local\BasaltTrayInstall";

    [STAThread]
    public static int Main(string[] args)
    {
        // The installer and the updater start the program with their own arguments, which Velopack answers here.
        // Updates are applied only by the tray, after the package matches the signed feed.
        VelopackApp.Build()
            .SetAutoApplyOnStartup(false)
            .OnBeforeUninstallFastCallback(_ => RemoveInstallation())
            .Run();

        var quiet = false;
        try
        {
            var commandLine = CommandLine.Parse(args);
            quiet = commandLine.Quiet;
            switch (commandLine.Command)
            {
                case Command.Tray:
                    RunTray(commandLine);
                    return 0;
                case Command.Service:
                    new ServiceRunner().Run(ReadInstallation(commandLine));
                    return 0;
                case Command.Install:
                case Command.Uninstall:
                case Command.Configure:
                    return Setup(commandLine, args);
                case Command.About:
                    RunAbout();
                    return 0;
                default:
                    throw new InvalidOperationException($"Command '{commandLine.Command}' is unsupported.");
            }
        }
        catch (Exception exception) when (Environment.UserInteractive)
        {
            if (!quiet)
                MessageDialog.ShowError(Title, exception.Message);
            return 1;
        }
    }

    private static void RunTray(CommandLine commandLine)
    {
        using var mutex = new Mutex(true, TrayMutexName, out var first);
        if (!first)
            return;
        using var tray = new TrayApplication(commandLine.BasaltDirectory, commandLine.StartService);
        tray.Run();
    }

    private static void RunAbout()
    {
        using var about = new AboutWindow(null, ServerState.Stopped, NativeWindow.QuitMessageLoop);
        NativeWindow.RunMessageLoop();
    }

    /// <summary>
    /// Runs when the user uninstalls the program: removes the tray's start at sign-in and the service, whose
    /// removal asks for elevation.
    /// </summary>
    private static void RemoveInstallation()
    {
        AutostartSetting.Set(false);
        if (InstalledService.FindBasaltDirectory() is null)
            return;
        try
        {
            Elevation.Run([nameof(Command.Uninstall), CommandLine.QuietOption]);
        }
        catch (Win32Exception)
        {
            // The user declined the elevation. The uninstaller shows no messages of the program, and the
            // service stays registered.
        }
    }

    private static int Setup(CommandLine commandLine, string[] args)
    {
        var installer = new ServiceInstaller();
        if (!Elevation.IsElevated)
        {
            if (commandLine.Command == Command.Install)
                return Install(installer, commandLine, args);
            var exitCode = Elevation.Run([.. args, CommandLine.UserOption, ReadCurrentUser().Value]);
            if (exitCode == 0 && commandLine.Command == Command.Uninstall)
                AutostartSetting.Set(false);
            return exitCode;
        }

        switch (commandLine.Command)
        {
            case Command.Uninstall:
                installer.Uninstall();
                // A run that starts elevated has no caller behind it and owns the user's settings itself.
                if (commandLine.UserSid is null)
                    AutostartSetting.Set(false);
                break;
            case Command.Configure:
                installer.SetAutoStart(commandLine.AutoStart);
                // The tray shows the new start type in its menu.
                return 0;
            case Command.Install:
            {
                // The unelevated process behind this copy has given the folders their access rules and passes
                // the SID of its user. An installation that starts elevated has no such process behind it.
                var user = commandLine.UserSid ?? throw new InvalidOperationException(
                    "Installation from an elevated process is unsupported.");
                var installation = ReadInstallation(commandLine);
                installation.RequireFiles();
                installer.Register(installation, new SecurityIdentifier(user), commandLine.AutoStart);
                break;
            }
            default:
                throw new InvalidOperationException($"Command '{commandLine.Command}' is unsupported.");
        }
        if (!commandLine.Quiet)
        {
            MessageDialog.ShowInformation(Title,
                $"{commandLine.Command} of service '{ServiceIdentity.Name}' is complete.");
        }
        return 0;
    }

    /// <summary>
    /// The installation in the unelevated process the user started. The folders get their access rules with the
    /// rights of the user, and an elevated copy registers the service. A failed registration takes the rules back.
    /// </summary>
    private static int Install(ServiceInstaller installer, CommandLine commandLine, string[] args)
    {
        // One installation of the session runs at a time, from the check for an installed service to the end of
        // the rollback. A rollback purges the rules of the service account, whichever installation gave them.
        using var mutex = new Mutex(true, InstallMutexName, out var first);
        if (!first)
        {
            throw new InvalidOperationException(
                $"Installation of service '{ServiceIdentity.Name}' is already running.");
        }

        var installation = ReadInstallation(commandLine);
        installation.RequireFiles();
        if (InstalledService.FindBasaltDirectory() is not null)
            throw new InvalidOperationException($"Service '{ServiceIdentity.Name}' is already installed.");

        var granted = installer.GrantFolderAccess(installation);
        var registered = false;
        try
        {
            // The elevated copy may run as another account. The caller's SID travels with the arguments.
            var exitCode = Elevation.Run([.. args, CommandLine.UserOption, ReadCurrentUser().Value]);
            registered = exitCode == 0;
            return exitCode;
        }
        finally
        {
            if (!registered)
                installer.RevokeFolderAccess(granted);
        }
    }

    private static SecurityIdentifier ReadCurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User ?? throw new InvalidOperationException("SID of the user is missing.");
    }

    private static BasaltInstallation ReadInstallation(CommandLine commandLine) =>
        new(commandLine.BasaltDirectory
            ?? throw new ArgumentException($"Value of '{CommandLine.DirectoryOption}' is missing."));
}
