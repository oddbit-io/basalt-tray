using Velopack;
using Velopack.Exceptions;
using Velopack.Sources;

namespace BasaltTray.Updates;

/// <summary>
/// Installs only full packages that match the signed feed, never a lower version, and checks cached packages
/// again before use.
/// </summary>
public class VerifiedUpdateManager : UpdateManager
{
    private const int DisableDeltas = -1;

    public VerifiedUpdateManager(IUpdateSource source, string channel)
        : base(source, new UpdateOptions
        {
            ExplicitChannel = channel,
            AllowVersionDowngrade = false,
            MaximumDeltasBeforeFallback = DisableDeltas,
        })
    {
    }

    public override async Task DownloadUpdatesAsync(UpdateInfo updates, Action<int>? progress = null,
        CancellationToken cancelToken = default)
    {
        RequireSha256(updates.TargetFullRelease);
        await base.DownloadUpdatesAsync(updates, progress, cancelToken).ConfigureAwait(false);
        await VerifyReleaseAsync(updates.TargetFullRelease).ConfigureAwait(false);
    }

    /// <summary>Revalidates the package immediately before handing it to the installer.</summary>
    public Task VerifyReleaseAsync(VelopackAsset release)
    {
        RequireSha256(release);
        return VerifyPackageChecksumAsync(release);
    }

    private static void RequireSha256(VelopackAsset release)
    {
        if (string.IsNullOrWhiteSpace(release.SHA256))
            throw new ChecksumFailedException(release.FileName, "SHA-256 of the package in the signed feed is missing.");
    }
}
