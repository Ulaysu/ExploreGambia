using ExploreGambia.API.Data;
using ExploreGambia.API.Models.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExploreGambia.API.Services.Verification;

public sealed class OrphanedPrivateDocumentStore(
    IServiceScopeFactory serviceScopeFactory,
    TimeProvider timeProvider)
    : IOrphanedPrivateDocumentStore
{
    public async Task EnqueueAsync(
        string storageKey,
        string cleanupErrorType,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(cleanupErrorType);

        await using var scope = serviceScopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider
            .GetRequiredService<ExploreGambiaDbContext>();
        var existing = await dbContext.OrphanedPrivateDocuments
            .SingleOrDefaultAsync(
                value => value.StorageKey == storageKey,
                cancellationToken);
        var attemptedAt = timeProvider.GetUtcNow().UtcDateTime;

        if (existing is null)
        {
            dbContext.OrphanedPrivateDocuments.Add(
                new OrphanedPrivateDocument
                {
                    OrphanedPrivateDocumentId = Guid.NewGuid(),
                    StorageKey = storageKey,
                    CreatedAt = attemptedAt,
                    CleanupAttempts = 1,
                    LastCleanupAttemptAt = attemptedAt,
                    LastCleanupErrorType = cleanupErrorType
                });
        }
        else
        {
            existing.CleanupAttempts++;
            existing.LastCleanupAttemptAt = attemptedAt;
            existing.LastCleanupErrorType = cleanupErrorType;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
