using System.Security.AccessControl;
using System.Security.Principal;

namespace BasaltTray.Setup;

/// <summary>Inherited access rules of one account on a folder.</summary>
public class FolderAccess
{
    public void Grant(string directory, IdentityReference account, FileSystemRights rights)
    {
        var info = new DirectoryInfo(directory);
        var security = info.GetAccessControl(AccessControlSections.Access);
        security.AddAccessRule(new FileSystemAccessRule(account, rights,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
            AccessControlType.Allow));
        info.SetAccessControl(security);
    }

    public void Revoke(string directory, IdentityReference account)
    {
        var info = new DirectoryInfo(directory);
        var security = info.GetAccessControl(AccessControlSections.Access);
        security.PurgeAccessRules(account);
        info.SetAccessControl(security);
    }
}
