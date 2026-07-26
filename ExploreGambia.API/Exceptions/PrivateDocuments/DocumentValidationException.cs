namespace ExploreGambia.API.Exceptions;

/// <summary>
/// Represents a provider-independent validation failure for an untrusted
/// private-document upload.
/// </summary>
public sealed class DocumentValidationException : Exception
{
    public DocumentValidationException(string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
    }

    public DocumentValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(innerException);
    }
}
