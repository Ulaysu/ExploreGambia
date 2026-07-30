using ExploreGambia.API.Data;
using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExploreGambia.API.Services.Verification;

public sealed class AuthenticatedGuideResolver(
    ExploreGambiaDbContext dbContext) : IAuthenticatedGuideResolver
{
    public async Task<TourGuide> ResolveAsync(
        string authenticatedUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(authenticatedUserId))
        {
            throw new AuthenticationFailedException(
                "The authenticated user identifier is unavailable.");
        }

        return await dbContext.TourGuides
            .Include(guide => guide.Verification)
            .SingleOrDefaultAsync(
                guide => guide.UserId == authenticatedUserId,
                cancellationToken)
            ?? throw new GuideProfileNotFoundException();
    }
}
