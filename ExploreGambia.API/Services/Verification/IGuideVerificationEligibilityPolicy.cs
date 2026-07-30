using ExploreGambia.API.Models.Domain;

namespace ExploreGambia.API.Services.Verification;

public interface IGuideVerificationEligibilityPolicy
{
    void EnsureCanSubmit(ProviderVerification? verification);
}
