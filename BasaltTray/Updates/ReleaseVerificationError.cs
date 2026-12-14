namespace BasaltTray.Updates;

public enum ReleaseVerificationError
{
    /// <summary>The server has no manifest or signature.</summary>
    SignatureMissing,
    InvalidSignature,
    UntrustedSignature,
    InvalidManifest,
    ManifestMismatch,
    FeedHashMismatch,
}
