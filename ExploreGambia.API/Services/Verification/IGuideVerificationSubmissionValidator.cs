using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Models.Verification;

namespace ExploreGambia.API.Services.Verification;

public interface IGuideVerificationSubmissionValidator
{
    ValidatedGuideVerificationMetadata Validate(
        SubmitGuideVerificationRequestDto request);
}
