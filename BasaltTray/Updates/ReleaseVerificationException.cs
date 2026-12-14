namespace BasaltTray.Updates;

/// <summary>The update server returned a release that carries no proof of being signed for this installation.</summary>
public class ReleaseVerificationException : Exception
{
    public ReleaseVerificationException(ReleaseVerificationError error, string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Error = error;
    }

    public ReleaseVerificationError Error { get; }
}
