namespace BasaltTray.Updates;

/// <summary>
/// Signed description of the channel's Velopack feed, published beside it as <c>release-manifest.{channel}.json</c>.
/// </summary>
public class ReleaseManifest
{
    public required int FormatVersion { get; init; }

    public required string AppId { get; init; }

    public required string Channel { get; init; }

    /// <summary>Hex SHA-256 of the feed file bytes.</summary>
    public required string FeedSha256 { get; init; }
}
