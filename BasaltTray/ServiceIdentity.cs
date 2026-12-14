using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace BasaltTray;

/// <summary>Names and limits of the registered Basalt server service.</summary>
public static class ServiceIdentity
{
    public const string Name = "BasaltServer";
    public const string DisplayName = "Basalt inference server";
    public const string Account = @"NT SERVICE\" + Name;

    /// <summary>The one privilege the service process keeps. It lets the process pass through folders.</summary>
    public const string RequiredPrivilege = "SeChangeNotifyPrivilege";

    /// <summary>How long a stop of the service may take: both Ctrl+C waits of the server and a margin.</summary>
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(90);

    // The start of a service SID in binary form: revision 1, six sub-authorities, the NT authority 5 and the
    // sub-authority 80 of service accounts.
    private static readonly byte[] ServiceSidPrefix = [1, 6, 0, 0, 0, 0, 0, 5, 80, 0, 0, 0];

    /// <summary>The SID of <see cref="Account"/>.</summary>
    public static SecurityIdentifier Sid { get; } = SidOf(Name);

    /// <summary>
    /// The SID of the account of a service. Windows derives it from the service name alone: the SHA-1 of the
    /// upper-case UTF-16 name gives the last five sub-authorities. The SID is known before the service is created.
    /// </summary>
    public static SecurityIdentifier SidOf(string serviceName)
    {
        var hash = SHA1.HashData(Encoding.Unicode.GetBytes(serviceName.ToUpperInvariant()));
        return new SecurityIdentifier([.. ServiceSidPrefix, .. hash], 0);
    }
}
