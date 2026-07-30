using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.Verification;

namespace ExploreGambia.API.Services.Verification;

public interface IGuideVerificationRecordFactory
{
    ProviderVerification Create(
        TourGuide guide,
        ValidatedGuideVerificationMetadata metadata,
        string frontStorageKey,
        string? backStorageKey,
        DateTime submittedAtUtc);

    void UpdateNotStarted(
        ProviderVerification verification,
        ValidatedGuideVerificationMetadata metadata,
        string frontStorageKey,
        string? backStorageKey,
        DateTime submittedAtUtc);

    void ResetForResubmission(
        ProviderVerification verification,
        ValidatedGuideVerificationMetadata metadata,
        string frontStorageKey,
        string? backStorageKey,
        DateTime submittedAtUtc);
}
