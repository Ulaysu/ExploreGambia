using ExploreGambia.API.Models.Domain;

namespace ExploreGambia.API.Services.Verification;

public interface IAuthenticatedGuideResolver
{
    Task<TourGuide> ResolveAsync(
        string authenticatedUserId,
        CancellationToken cancellationToken = default);
}
