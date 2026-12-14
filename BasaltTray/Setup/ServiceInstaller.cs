using System.Security.AccessControl;
using System.Security.Principal;
using BasaltTray.Interop;

namespace BasaltTray.Setup;

/// <summary>Installs and removes the Basalt server service together with the rights it needs.</summary>
public class ServiceInstaller
{
    private readonly ServiceManager _manager = new();
    private readonly FolderAccess _access = new();

    public void Install(BasaltInstallation installation, SecurityIdentifier user, bool autoStart)
    {
        var commandLine = ServiceCommandLine.Format(ProgramLocation.ExecutablePath, installation.Root);
        _manager.Create(ServiceIdentity.Name, ServiceIdentity.DisplayName, commandLine, ServiceIdentity.Account,
            autoStart);
        var account = new NTAccount(ServiceIdentity.Account);
        var granted = new List<string>();
        try
        {
            Grant(installation.Root, FileSystemRights.Modify);
            if (installation.PythonHome is { } python)
                Grant(python, FileSystemRights.ReadAndExecute);
            Grant(ProgramLocation.AccessRoot, FileSystemRights.ReadAndExecute);
            _manager.AllowControl(ServiceIdentity.Name, user);
        }
        catch
        {
            foreach (var directory in granted)
                _access.Revoke(directory, account);
            _manager.Delete(ServiceIdentity.Name);
            throw;
        }

        void Grant(string directory, FileSystemRights rights)
        {
            _access.Grant(directory, account, rights);
            granted.Add(directory);
        }
    }

    public void SetAutoStart(bool autoStart) => _manager.SetAutoStart(ServiceIdentity.Name, autoStart);

    public void Uninstall()
    {
        var directory = InstalledService.FindBasaltDirectory()
                        ?? throw new InvalidOperationException($"Service '{ServiceIdentity.Name}' is missing.");
        _manager.StopAndWait(ServiceIdentity.Name, ServiceIdentity.StopTimeout);

        // The Basalt folder may be gone or half-updated by now. Rights are revoked on the folders that remain.
        var account = new NTAccount(ServiceIdentity.Account);
        var installation = new BasaltInstallation(directory);
        string?[] folders = [installation.Root, installation.PythonHome, ProgramLocation.AccessRoot];
        foreach (var folder in folders)
        {
            if (Directory.Exists(folder))
                _access.Revoke(folder, account);
        }
        _manager.Delete(ServiceIdentity.Name);
    }
}
