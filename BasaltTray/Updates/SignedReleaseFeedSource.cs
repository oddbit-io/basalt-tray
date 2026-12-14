using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;

namespace BasaltTray.Updates;

/// <summary>
/// Velopack update source that hands out the channel feed only after its signed manifest proves the feed bytes
/// were released for this program and channel. Velopack then checks every downloaded package against the
/// SHA-256 in that feed.
/// </summary>
public class SignedReleaseFeedSource : IUpdateSource
{
    private const int SupportedManifestFormat = 1;
    private const int MaxManifestBytes = 16 * 1024;

    private readonly Uri _baseUri;
    private readonly IFileDownloader _downloader;
    private readonly ReleaseSignatureVerifier _verifier;
    private readonly SimpleWebSource _packageSource;

    /// <param name="baseUri">Release folder on the update server.</param>
    public SignedReleaseFeedSource(Uri baseUri, IFileDownloader downloader, ReleaseSignatureVerifier verifier)
    {
        _baseUri = baseUri.AbsoluteUri.EndsWith('/') ? baseUri : new Uri(baseUri.AbsoluteUri + "/");
        _downloader = downloader;
        _verifier = verifier;
        _packageSource = new SimpleWebSource(_baseUri, downloader);
    }

    public async Task<VelopackAssetFeed> GetReleaseFeed(IVelopackLogger logger, string? appId, string channel,
        Guid? stagingId = null, VelopackAsset? latestLocalRelease = null)
    {
        var manifestFileName = $"release-manifest.{channel}.json";
        var manifestBytes = await DownloadSignedFileAsync(manifestFileName).ConfigureAwait(false);
        var signature = await DownloadSignedFileAsync(manifestFileName + ".asc").ConfigureAwait(false);
        if (manifestBytes.Length > MaxManifestBytes)
            throw new ReleaseVerificationException(ReleaseVerificationError.InvalidManifest,
                $"Release manifest of {manifestBytes.Length} bytes exceeds {MaxManifestBytes} bytes.");

        _verifier.Verify(manifestBytes, signature);
        var manifest = ParseManifest(manifestBytes);
        if (manifest.FormatVersion != SupportedManifestFormat || manifest.AppId != appId
                                                              || manifest.Channel != channel)
            throw new ReleaseVerificationException(ReleaseVerificationError.ManifestMismatch,
                $"Release manifest names {manifest.AppId}/{manifest.Channel} format {manifest.FormatVersion} " +
                $"where {appId}/{channel} format {SupportedManifestFormat} is expected.");

        var feedFileName = $"releases.{channel}.json";
        var feedBytes = await _downloader.DownloadBytes(FileUrl(feedFileName)).ConfigureAwait(false);
        if (!Convert.ToHexString(SHA256.HashData(feedBytes))
                .Equals(manifest.FeedSha256, StringComparison.OrdinalIgnoreCase))
            throw new ReleaseVerificationException(ReleaseVerificationError.FeedHashMismatch,
                $"Feed '{feedFileName}' mismatches the signed release manifest.");

        return VelopackAssetFeed.FromJson(DecodeUtf8(feedBytes));
    }

    public Task DownloadReleaseEntry(IVelopackLogger logger, VelopackAsset releaseEntry, string localFile,
        Action<int> progress, CancellationToken cancelToken) =>
        _packageSource.DownloadReleaseEntry(logger, releaseEntry, localFile, progress, cancelToken);

    private static ReleaseManifest ParseManifest(byte[] manifestBytes)
    {
        try
        {
            return JsonSerializer.Deserialize(DecodeUtf8(manifestBytes),
                       ReleaseManifestJsonContext.Default.ReleaseManifest)
                   ?? throw new ReleaseVerificationException(ReleaseVerificationError.InvalidManifest,
                       "Release manifest is empty.");
        }
        catch (JsonException exception)
        {
            throw new ReleaseVerificationException(ReleaseVerificationError.InvalidManifest,
                "Release manifest has invalid JSON.", exception);
        }
    }

    // Hashes and signatures cover the raw bytes. Decoding drops a UTF-8 BOM, which JSON parsers reject.
    private static string DecodeUtf8(byte[] bytes)
    {
        var span = bytes.AsSpan();
        if (span.StartsWith(Encoding.UTF8.Preamble))
            span = span[Encoding.UTF8.Preamble.Length..];
        return Encoding.UTF8.GetString(span);
    }

    private async Task<byte[]> DownloadSignedFileAsync(string fileName)
    {
        try
        {
            return await _downloader.DownloadBytes(FileUrl(fileName)).ConfigureAwait(false);
        }
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            throw new ReleaseVerificationException(ReleaseVerificationError.SignatureMissing,
                $"File '{fileName}' of the update server is missing.", exception);
        }
    }

    private string FileUrl(string fileName) => new Uri(_baseUri, fileName).AbsoluteUri;
}
