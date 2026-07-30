namespace ExploreGambia.API.Exceptions.Verification;

/// <summary>
/// Represents safe, client-correctable verification submission metadata errors.
/// </summary>
public sealed class VerificationSubmissionValidationException : Exception
{
    public VerificationSubmissionValidationException(
        IReadOnlyDictionary<string, string[]> errors)
        : base("The verification submission is invalid.")
    {
        ArgumentNullException.ThrowIfNull(errors);

        Errors = errors.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToArray(),
            StringComparer.Ordinal);
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
