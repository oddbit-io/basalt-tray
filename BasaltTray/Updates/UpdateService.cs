using Velopack;

namespace BasaltTray.Updates;

/// <summary>Finds, downloads and applies releases of the program from its signed feed.</summary>
/// <remarks>Updates exist only for a copy that the Velopack installer put in place.</remarks>
public class UpdateService
{
    /// <summary>The Velopack package id, which the release manifest names as its application.</summary>
    public const string AppId = "BasaltTray";

    // Installed copies subscribe to this channel name.
    private const string Channel = "win";
    private static readonly Uri FeedAddress = new("https://basalt-tray.oddbit.io/releases");

    private VerifiedUpdateManager? _manager;

    /// <summary>The update that the last <see cref="CheckAsync"/> found, or null. Every check replaces it.</summary>
    public UpdateInfo? Available { get; private set; }

    private VerifiedUpdateManager Manager => _manager ??= new VerifiedUpdateManager(
        new SignedReleaseFeedSource(FeedAddress, new BoundedHttpClientFileDownloader(),
            ReleaseSignatureVerifier.CreateForReleases()),
        Channel);

    public static string VersionOf(UpdateInfo update) => update.TargetFullRelease.Version.ToFullString();

    /// <summary>Reads the signed feed and returns the newer version it holds, or null.</summary>
    public async Task<UpdateInfo?> CheckAsync()
    {
        Available = await Manager.CheckForUpdatesAsync();
        return Available;
    }

    public Task DownloadAsync(UpdateInfo update) => Manager.DownloadUpdatesAsync(update);

    /// <summary>
    /// Checks the downloaded package of <paramref name="update"/> against the signed feed again and hands it to
    /// the updater, which installs it after this process exits and starts the program with
    /// <paramref name="restartArguments"/>.
    /// </summary>
    public async Task ApplyAfterExitAsync(UpdateInfo update, string[] restartArguments)
    {
        var release = update.TargetFullRelease;
        await Manager.VerifyReleaseAsync(release);
        Manager.WaitExitThenApplyUpdates(release, silent: true, restart: true, restartArguments);
    }
}
