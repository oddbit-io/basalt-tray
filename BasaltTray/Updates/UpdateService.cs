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
    private UpdateInfo? _available;

    /// <summary>The version that <see cref="CheckAsync"/> found, or null.</summary>
    public string? AvailableVersion => _available?.TargetFullRelease.Version.ToFullString();

    private VerifiedUpdateManager Manager => _manager ??= new VerifiedUpdateManager(
        new SignedReleaseFeedSource(FeedAddress, new BoundedHttpClientFileDownloader(),
            ReleaseSignatureVerifier.CreateForReleases()),
        Channel);

    /// <summary>Reads the signed feed and returns whether it holds a newer version.</summary>
    public async Task<bool> CheckAsync()
    {
        _available = await Manager.CheckForUpdatesAsync();
        return _available is not null;
    }

    public Task DownloadAsync() => Manager.DownloadUpdatesAsync(RequireAvailable());

    /// <summary>
    /// Checks the downloaded package against the signed feed again and hands it to the updater, which installs
    /// it after this process exits and starts the program with <paramref name="restartArguments"/>.
    /// </summary>
    public async Task ApplyAfterExitAsync(string[] restartArguments)
    {
        var release = RequireAvailable().TargetFullRelease;
        await Manager.VerifyReleaseAsync(release);
        Manager.WaitExitThenApplyUpdates(release, silent: true, restart: true, restartArguments);
    }

    private UpdateInfo RequireAvailable() =>
        _available ?? throw new InvalidOperationException("Available update is missing.");
}
