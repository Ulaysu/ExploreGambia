namespace ExploreGambia.API.Models.Domain;

/// <summary>
/// Durably records a private document that could not be removed during
/// compensating cleanup. The opaque key is retained for a later retry.
/// </summary>
public sealed class OrphanedPrivateDocument
{
    public Guid OrphanedPrivateDocumentId { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public int CleanupAttempts { get; set; }

    public DateTime? LastCleanupAttemptAt { get; set; }

    public string? LastCleanupErrorType { get; set; }
}
