using ExploreGambia.API.Models.Domain;

namespace ExploreGambia.API.Models.Verification;

/// <summary>
/// Normalized, validated non-file metadata for a Guide verification submission.
/// </summary>
public sealed record ValidatedGuideVerificationMetadata(
    IdentityDocumentType DocumentType,
    string IssuingCountry,
    string? DocumentNumberLastFour,
    DateOnly DocumentExpiryDate);
