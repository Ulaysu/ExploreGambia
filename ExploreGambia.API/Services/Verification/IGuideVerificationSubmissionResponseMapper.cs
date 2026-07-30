using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;

namespace ExploreGambia.API.Services.Verification;

public interface IGuideVerificationSubmissionResponseMapper
{
    GuideVerificationSubmissionResponseDto Map(
        ProviderVerification verification);
}
