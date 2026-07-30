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

    public void UpdateNotStarted(
        ProviderVerification verification,
        ValidatedGuideVerificationMetadata metadata,
        string frontStorageKey,
        string? backStorageKey,
        DateTime submittedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(verification);

        if (verification.Status != VerificationStatus.NotStarted)
        {
            throw new InvalidOperationException(
                "Only a not-started verification can use the initial update path.");
        }

        ValidateSubmissionValues(
            metadata,
            frontStorageKey,
            backStorageKey,
            submittedAtUtc);

        verification.Status = VerificationStatus.PendingReview;
        verification.DocumentType = metadata.DocumentType.ToString();
        verification.IssuingCountry = metadata.IssuingCountry;
        verification.MaskedDocumentNumber = metadata.MaskedDocumentNumber;
        verification.DocumentExpiryDate = metadata.DocumentExpiryDate;
        verification.TemporaryDocumentFrontKey = frontStorageKey;
        verification.TemporaryDocumentBackKey = backStorageKey;
        verification.SubmittedAt = submittedAtUtc;
        verification.EvidenceDeletionStatus = EvidenceDeletionStatus.Pending;
        verification.EvidenceDeletionAttempts = 0;
        verification.EvidenceDeletedAt = null;
        verification.LastEvidenceDeletionAttemptAt = null;
        verification.LastEvidenceDeletionError = null;
        verification.UpdatedAt = submittedAtUtc;
    }

    public void ResetForResubmission(
        ProviderVerification verification,
        ValidatedGuideVerificationMetadata metadata,
        string frontStorageKey,
        string? backStorageKey,
        DateTime submittedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(verification);

        if (verification.Status is not (
                VerificationStatus.Rejected or
                VerificationStatus.ReverificationRequired))
        {
            throw new InvalidOperationException(
                "Only rejected or reverification-required records can be resubmitted.");
        }

        ValidateSubmissionValues(
            metadata,
            frontStorageKey,
            backStorageKey,
            submittedAtUtc);

        verification.Status = VerificationStatus.PendingReview;
        verification.DocumentType = metadata.DocumentType.ToString();
        verification.IssuingCountry = metadata.IssuingCountry;
        verification.MaskedDocumentNumber = metadata.MaskedDocumentNumber;
        verification.DocumentExpiryDate = metadata.DocumentExpiryDate;
        verification.TemporaryDocumentFrontKey = frontStorageKey;
        verification.TemporaryDocumentBackKey = backStorageKey;
        verification.SubmittedAt = submittedAtUtc;
        verification.ReviewedAt = null;
        verification.ReviewedByUserId = null;
        verification.ReviewReason = null;
        verification.EvidenceDeletionStatus = EvidenceDeletionStatus.Pending;
        verification.EvidenceDeletionAttempts = 0;
        verification.EvidenceDeletedAt = null;
        verification.LastEvidenceDeletionAttemptAt = null;
        verification.LastEvidenceDeletionError = null;
        verification.UpdatedAt = submittedAtUtc;
    }

    private static void ValidateSubmissionValues(
        ValidatedGuideVerificationMetadata metadata,
        string frontStorageKey,
        string? backStorageKey,
        DateTime submittedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentException.ThrowIfNullOrWhiteSpace(frontStorageKey);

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
    }
}
