namespace ExploreGambia.API.Exceptions;

/// <summary>
/// Represents a missing private document during a backend read.
/// </summary>
public sealed class DocumentNotFoundException : Exception
{
    public const string SafeMessage =
        "The requested private document was not found.";

    public DocumentNotFoundException()
        : base(SafeMessage)
    {
    }

    public DocumentNotFoundException(Exception innerException)
        : base(SafeMessage, innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);
    }
}
