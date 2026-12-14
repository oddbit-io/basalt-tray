using System.Security.AccessControl;
using System.Security.Principal;

namespace BasaltTray.Setup;

/// <summary>Inherited access rules of one account on a folder.</summary>
public class FolderAccess
{
    /// <summary>
    /// Adds an inherited rule for the account with the rights of the current user. Returns false when the current
    /// user has no right to change the access rules of the folder.
    /// </summary>
    public bool TryGrant(string directory, IdentityReference account, FileSystemRights rights)
    {
        var info = new DirectoryInfo(directory);
        try
        {
            var security = info.GetAccessControl(AccessControlSections.Access);
            security.AddAccessRule(new FileSystemAccessRule(account, rights,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                AccessControlType.Allow));
            info.SetAccessControl(security);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether an allow rule that applies to the folder itself gives the rights to one of the identities. The
    /// answer reads the allow rules of this one folder.
    /// </summary>
    public bool Allows(string directory, IEnumerable<SecurityIdentifier> identities, FileSystemRights rights)
    {
        var security = new DirectoryInfo(directory).GetAccessControl(AccessControlSections.Access);
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType == AccessControlType.Allow
                && !rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly)
                && (rule.FileSystemRights & rights) == rights
                && identities.Contains((SecurityIdentifier)rule.IdentityReference))
                return true;
        }
        return false;
    }

    public void Revoke(string directory, IdentityReference account)
    {
        var info = new DirectoryInfo(directory);
        var security = info.GetAccessControl(AccessControlSections.Access);
        security.PurgeAccessRules(account);
        info.SetAccessControl(security);
    }
}
