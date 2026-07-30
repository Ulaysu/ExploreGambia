namespace ExploreGambia.API.Models.DTOs;

/// <summary>
/// Safe public representation of an accepted Guide verification submission.
/// Private evidence identifiers and review details are never exposed.
/// </summary>
public sealed record GuideVerificationSubmissionResponseDto(
    Guid VerificationId,
    string Status,
    string DocumentType,
    string IssuingCountry,
    DateOnly DocumentExpiryDate,
    DateTime SubmittedAt);
