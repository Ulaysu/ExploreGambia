namespace ExploreGambia.API.Exceptions;

/// <summary>
/// Represents missing, invalid, or unsafe private-document storage
/// configuration.
/// </summary>
public sealed class DocumentConfigurationException : Exception
{
    public const string SafeMessage =
        "Private document storage is not configured safely.";

    public DocumentConfigurationException()
        : base(SafeMessage)
    {
    }

    public DocumentConfigurationException(Exception innerException)
        : base(SafeMessage, innerException)
    {
        ArgumentNullException.ThrowIfNull(innerException);
    }
}
