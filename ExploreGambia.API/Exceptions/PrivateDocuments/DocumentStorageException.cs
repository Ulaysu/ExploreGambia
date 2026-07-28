namespace ExploreGambia.API.Exceptions;

/// <summary>
/// Represents a provider failure while uploading, reading, or deleting a
/// private document.
/// </summary>
public sealed class DocumentStorageException : Exception
{
    public const string SafeMessage =
        "The private document storage operation could not be completed.";

    public DocumentStorageException()
        : base(SafeMessage)
    {
    }

    public DocumentStorageException(Exception innerException)
        : base(SafeMessage, innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);
    }
}
