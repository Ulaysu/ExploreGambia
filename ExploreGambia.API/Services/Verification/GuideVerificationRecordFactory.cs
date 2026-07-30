using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.Verification;

namespace ExploreGambia.API.Services.Verification;

public sealed class GuideVerificationRecordFactory
    : IGuideVerificationRecordFactory
{
    public ProviderVerification Create(
        TourGuide guide,
        ValidatedGuideVerificationMetadata metadata,
        string frontStorageKey,
        string? backStorageKey,
        DateTime submittedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(guide);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentException.ThrowIfNullOrWhiteSpace(frontStorageKey);

        if (guide.TourGuideId == Guid.Empty)
        {
            throw new ArgumentException(
                "Guide identifier must not be empty.",
                nameof(guide));
        }

        if (backStorageKey is not null &&
            string.IsNullOrWhiteSpace(backStorageKey))
        {
            throw new ArgumentException(
                "Back storage key must not be empty when supplied.",
                nameof(backStorageKey));
        }

        if (submittedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "Submission timestamp must be UTC.",
                nameof(submittedAtUtc));
        }

        var verification = new ProviderVerification
        {
            ProviderVerificationId = Guid.NewGuid(),
            TourGuideId = guide.TourGuideId,
            TourGuide = guide,
            Status = VerificationStatus.PendingReview,
            DocumentType = metadata.DocumentType.ToString(),
            IssuingCountry = metadata.IssuingCountry,
            MaskedDocumentNumber = metadata.MaskedDocumentNumber,
            DocumentExpiryDate = metadata.DocumentExpiryDate,
            TemporaryDocumentFrontKey = frontStorageKey,
            TemporaryDocumentBackKey = backStorageKey,
            SubmittedAt = submittedAtUtc,
            EvidenceDeletionStatus = EvidenceDeletionStatus.Pending,
            EvidenceDeletionAttempts = 0,
            CreatedAt = submittedAtUtc
        };

        guide.Verification = verification;
        return verification;
    }
}
