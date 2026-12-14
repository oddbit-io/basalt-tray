using Org.BouncyCastle.Bcpg;
using Org.BouncyCastle.Bcpg.OpenPgp;
using Org.BouncyCastle.Bcpg.Sig;

namespace BasaltTray.Updates;

/// <summary>
/// Verifies detached OpenPGP signatures made by a release signing subkey of one trusted key. A subkey signs
/// releases only while the primary key binds it for signing and it is neither revoked nor expired. The primary
/// key itself only certifies subkeys.
/// </summary>
public class ReleaseSignatureVerifier
{
    private const string ReleaseKeyResource = "BasaltTray.Updates.release-signing-key.asc";

    // Bounds the input before the OpenPGP parser sees it. Real signatures are under 2 KiB.
    private const int MaxSignatureBytes = 16 * 1024;

    private static readonly HashAlgorithmTag[] AcceptedHashAlgorithms =
        [HashAlgorithmTag.Sha256, HashAlgorithmTag.Sha384, HashAlgorithmTag.Sha512];

    // Tolerates a client clock that runs behind the release machine.
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromDays(1);

    private readonly Dictionary<long, ReleaseSigningKey> _signingKeys = new();
    private readonly TimeProvider _clock;

    /// <param name="armoredPublicKeyRing">Public key ring of the release key with its signing subkeys.</param>
    /// <param name="clock">Clock for expiration checks.</param>
    /// <exception cref="InvalidDataException">The ring holds no valid signing subkey.</exception>
    public ReleaseSignatureVerifier(Stream armoredPublicKeyRing, TimeProvider clock)
    {
        _clock = clock;
        var ring = new PgpPublicKeyRing(PgpUtilities.GetDecoderStream(armoredPublicKeyRing));
        var primary = ring.GetPublicKey();
        if (!IsRevoked(primary))
        {
            foreach (var key in ring.GetPublicKeys().Where(key => !key.IsMasterKey))
            {
                if (ReadSigningSubkey(primary, key) is { } signingKey)
                    _signingKeys.Add(key.KeyId, signingKey);
            }
        }

        if (_signingKeys.Count == 0)
            throw new InvalidDataException("Signing subkey of the release key ring is missing.");
    }

    /// <summary>Creates the verifier of the release signing key embedded in the program.</summary>
    public static ReleaseSignatureVerifier CreateForReleases()
    {
        using var stream = typeof(ReleaseSignatureVerifier).Assembly.GetManifestResourceStream(ReleaseKeyResource)
                           ?? throw new InvalidOperationException(
                               $"Embedded resource '{ReleaseKeyResource}' is missing.");
        return new ReleaseSignatureVerifier(stream, TimeProvider.System);
    }

    /// <summary>
    /// Accepts <paramref name="data"/> when any signature in the armored detached signature block is a valid
    /// binary-document signature by a trusted signing subkey, made while it was valid.
    /// </summary>
    /// <exception cref="ReleaseVerificationException">No trusted signature covers the data.</exception>
    public void Verify(byte[] data, byte[] armoredSignature)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var foundTrustedSignature = false;
        foreach (var signature in ReadSignatures(armoredSignature))
        {
            if (!_signingKeys.TryGetValue(signature.KeyId, out var signingKey)
                || signature.SignatureType != PgpSignature.BinaryDocument
                || !AcceptedHashAlgorithms.Contains(signature.HashAlgorithm)
                || !signingKey.IsValidFor(signature.CreationTime, now, MaxClockSkew))
                continue;

            foundTrustedSignature = true;
            signature.InitVerify(signingKey.Key);
            signature.Update(data);
            if (signature.Verify())
                return;
        }

        throw foundTrustedSignature
            ? new ReleaseVerificationException(ReleaseVerificationError.InvalidSignature,
                "Signature of the release manifest mismatches the signed data.")
            : new ReleaseVerificationException(ReleaseVerificationError.UntrustedSignature,
                "Signature by a valid release signing subkey is missing.");
    }

    /// <summary>Returns the subkey when its newest valid binding marks it for signing and it is unrevoked.</summary>
    private static ReleaseSigningKey? ReadSigningSubkey(PgpPublicKey primary, PgpPublicKey subkey)
    {
        var binding = subkey.GetSignaturesOfType(PgpSignature.SubkeyBinding)
            .Where(signature => VerifiesSubkey(signature, primary, subkey))
            .MaxBy(signature => signature.CreationTime);
        var packets = binding?.GetHashedSubPackets();
        if (packets is null || (packets.GetKeyFlags() & KeyFlags.SignData) == 0)
            return null;

        if (subkey.GetSignaturesOfType(PgpSignature.SubkeyRevocation)
            .Any(signature => VerifiesSubkey(signature, primary, subkey)))
            return null;

        var validSeconds = packets.GetKeyExpirationTime();
        return new ReleaseSigningKey
        {
            Key = subkey,
            ExpiresAt = validSeconds > 0 ? subkey.CreationTime.AddSeconds(validSeconds) : null,
        };
    }

    private static bool VerifiesSubkey(PgpSignature signature, PgpPublicKey primary, PgpPublicKey subkey)
    {
        signature.InitVerify(primary);
        return signature.VerifyCertification(primary, subkey);
    }

    private static bool IsRevoked(PgpPublicKey primary) =>
        primary.GetSignaturesOfType(PgpSignature.KeyRevocation).Any(signature =>
        {
            signature.InitVerify(primary);
            return signature.VerifyCertification(primary);
        });

    private static List<PgpSignature> ReadSignatures(byte[] armoredSignature)
    {
        if (armoredSignature.Length > MaxSignatureBytes)
            throw new ReleaseVerificationException(ReleaseVerificationError.InvalidSignature,
                $"Signature of {armoredSignature.Length} bytes exceeds {MaxSignatureBytes} bytes.");

        try
        {
            using var input = PgpUtilities.GetDecoderStream(new MemoryStream(armoredSignature));
            if (new PgpObjectFactory(input).NextPgpObject() is not PgpSignatureList signatures)
                throw new ReleaseVerificationException(ReleaseVerificationError.InvalidSignature,
                    "Signature packets of the signature file are missing.");

            var result = new List<PgpSignature>();
            for (var i = 0; i < signatures.Count; i++)
                result.Add(signatures[i]);
            return result;
        }
        catch (Exception exception) when (exception is IOException or PgpException)
        {
            throw new ReleaseVerificationException(ReleaseVerificationError.InvalidSignature,
                "Signature file has invalid OpenPGP data.", exception);
        }
    }
}
