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
        if (!Elevation.IsElevated)
        {
            // The elevated copy may run as another account. The caller's SID travels with the arguments.
            using var caller = WindowsIdentity.GetCurrent();
            var sid = caller.User?.Value ?? throw new InvalidOperationException("SID of the user is missing.");
            var exitCode = Elevation.Run([.. args, CommandLine.UserOption, sid]);
            if (exitCode == 0 && commandLine.Command == Command.Uninstall)
                AutostartSetting.Set(false);
            return exitCode;
        }

        var installer = new ServiceInstaller();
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
                using (var identity = WindowsIdentity.GetCurrent())
                {
                    var user = commandLine.UserSid is { } sid
                        ? new SecurityIdentifier(sid)
                        : identity.User ?? throw new InvalidOperationException("SID of the user is missing.");
                    var installation = ReadInstallation(commandLine);
                    installation.RequireFiles();
                    installer.Install(installation, user, commandLine.AutoStart);
                }
                break;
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

    private static BasaltInstallation ReadInstallation(CommandLine commandLine) =>
        new(commandLine.BasaltDirectory
            ?? throw new ArgumentException($"Value of '{CommandLine.DirectoryOption}' is missing."));
}
