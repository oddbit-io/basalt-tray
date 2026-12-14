using System.Security.AccessControl;
using System.Security.Principal;
using BasaltTray.Interop;

namespace BasaltTray.Setup;

/// <summary>Installs and removes the Basalt server service together with the rights it needs.</summary>
public class ServiceInstaller
{
    private readonly ServiceManager _manager = new();
    private readonly FolderAccess _access = new();

    /// <summary>
    /// Gives the service account access to the Basalt folder, its Python installation and the program folder.
    /// Returns the folders that received a rule.
    /// </summary>
    /// <remarks>
    /// The paths come from files the user controls. The process the user started calls this with the rights of
    /// that user, ahead of the registration that runs as administrator.
    /// </remarks>
    /// <exception cref="UnauthorizedAccessException">
    /// The user has no right to change the rules of a folder, and its rules give the service account less than
    /// it needs.
    /// </exception>
    public IEnumerable<string> GrantFolderAccess(BasaltInstallation installation)
    {
        // Every service token holds its own account and these groups.
        SecurityIdentifier[] serviceIdentities =
        [
            ServiceIdentity.Sid,
            new(WellKnownSidType.BuiltinUsersSid, null),
            new(WellKnownSidType.AuthenticatedUserSid, null),
            new(WellKnownSidType.WorldSid, null),
        ];
        var granted = new List<string>();
        try
        {
            Grant(installation.Root, FileSystemRights.Modify);
            if (installation.PythonHome is { } python)
                Grant(python, FileSystemRights.ReadAndExecute);
            Grant(ProgramLocation.AccessRoot, FileSystemRights.ReadAndExecute);
            return granted;
        }
        catch
        {
            RevokeFolderAccess(granted);
            throw;
        }

        void Grant(string directory, FileSystemRights rights)
        {
            if (_access.TryGrant(directory, ServiceIdentity.Sid, rights))
                granted.Add(directory);
            else if (!_access.Allows(directory, serviceIdentities, rights))
                throw new UnauthorizedAccessException(
                    $"Access of account '{ServiceIdentity.Account}' to folder '{directory}' is missing.");
        }
    }

    public void RevokeFolderAccess(IEnumerable<string> directories)
    {
        foreach (var directory in directories)
            _access.Revoke(directory, ServiceIdentity.Sid);
    }

    /// <summary>Registers the service and lets the user control it. Needs administrator rights.</summary>
    public void Register(BasaltInstallation installation, SecurityIdentifier user, bool autoStart)
    {
        var commandLine = ServiceCommandLine.Format(ProgramLocation.ExecutablePath, installation.Root);
        _manager.Create(ServiceIdentity.Name, ServiceIdentity.DisplayName, commandLine, ServiceIdentity.Account,
            autoStart);
        try
        {
            _manager.RequirePrivileges(ServiceIdentity.Name, [ServiceIdentity.RequiredPrivilege]);
            _manager.AllowControl(ServiceIdentity.Name, user);
        }
        catch
        {
            _manager.Delete(ServiceIdentity.Name);
            throw;
        }
    }

    public void SetAutoStart(bool autoStart) => _manager.SetAutoStart(ServiceIdentity.Name, autoStart);

    public void Uninstall()
    {
        var directory = InstalledService.FindBasaltDirectory()
                        ?? throw new InvalidOperationException($"Service '{ServiceIdentity.Name}' is missing.");
        _manager.StopAndWait(ServiceIdentity.Name, ServiceIdentity.StopTimeout);

        // The Basalt folder may be gone or half-updated by now. Rights are revoked on the folders that remain.
        var installation = new BasaltInstallation(directory);
        string?[] folders = [installation.Root, installation.PythonHome, ProgramLocation.AccessRoot];
        foreach (var folder in folders)
        {
            if (Directory.Exists(folder))
                _access.Revoke(folder, ServiceIdentity.Sid);
        }
        _manager.Delete(ServiceIdentity.Name);
    }
}
