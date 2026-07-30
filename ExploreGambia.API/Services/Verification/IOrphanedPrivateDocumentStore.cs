namespace ExploreGambia.API.Services.Verification;

public interface IOrphanedPrivateDocumentStore
{
    Task EnqueueAsync(
        string storageKey,
        string cleanupErrorType,
        CancellationToken cancellationToken = default);
}
