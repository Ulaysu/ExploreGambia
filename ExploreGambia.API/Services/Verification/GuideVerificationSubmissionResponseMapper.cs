using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;

namespace ExploreGambia.API.Services.Verification;

public sealed class GuideVerificationSubmissionResponseMapper
    : IGuideVerificationSubmissionResponseMapper
{
    public GuideVerificationSubmissionResponseDto Map(
        ProviderVerification verification)
    {
        ArgumentNullException.ThrowIfNull(verification);

        if (verification.Status != VerificationStatus.PendingReview ||
            verification.ProviderVerificationId == Guid.Empty ||
            string.IsNullOrWhiteSpace(verification.DocumentType) ||
            string.IsNullOrWhiteSpace(verification.IssuingCountry) ||
            verification.DocumentExpiryDate is null ||
            verification.SubmittedAt is null)
        {
            throw new InvalidOperationException(
                "The verification submission is incomplete.");
        }

        return new GuideVerificationSubmissionResponseDto(
            verification.ProviderVerificationId,
            verification.Status.ToString(),
            verification.DocumentType,
            verification.IssuingCountry,
            verification.DocumentExpiryDate.Value,
            verification.SubmittedAt.Value);
    }
}
