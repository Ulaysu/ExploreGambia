using ExploreGambia.API.Models.DTOs;

namespace ExploreGambia.API.Services.Verification;

public interface IGuideVerificationSubmissionService
{
    Task<GuideVerificationSubmissionResponseDto> SubmitAsync(
        string authenticatedUserId,
        SubmitGuideVerificationRequestDto request,
        CancellationToken cancellationToken = default);
}
