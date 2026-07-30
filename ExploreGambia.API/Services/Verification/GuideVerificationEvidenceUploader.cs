using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Models.Verification;
using ExploreGambia.API.Services.PrivateDocuments;
using Microsoft.AspNetCore.Http;

namespace ExploreGambia.API.Services.Verification;

public sealed class GuideVerificationEvidenceUploader(
    IPrivateDocumentStorage privateDocumentStorage,
    IOrphanedPrivateDocumentStore orphanedDocumentStore,
    ILogger<GuideVerificationEvidenceUploader> logger)
    : IGuideVerificationEvidenceUploader
{
    public async Task<StoredDocumentResult> UploadFrontAsync(
        IFormFile? documentFront,
        CancellationToken cancellationToken = default)
    {
        EnsureFileHasContent(
            documentFront,
            nameof(SubmitGuideVerificationRequestDto.DocumentFront),
            "Front evidence is required.");

        await using var content = documentFront!.OpenReadStream();
        return await privateDocumentStorage.UploadAsync(
            content,
            documentFront.FileName,
            documentFront.ContentType,
            cancellationToken);
    }

    public async Task<StoredDocumentResult?> UploadBackAsync(
        IdentityDocumentType documentType,
        IFormFile? documentBack,
        CancellationToken cancellationToken = default)
    {
        if (!IdentityDocumentPolicy.RequiresBackEvidence(documentType) &&
            documentBack is not null)
        {
            throw new VerificationSubmissionValidationException(
                new Dictionary<string, string[]>
                {
                    [nameof(SubmitGuideVerificationRequestDto.DocumentBack)] =
                        ["Back evidence is not accepted for this document type."]
                });
        }

        if (documentBack is null)
        {
            if (!IdentityDocumentPolicy.RequiresBackEvidence(documentType))
            {
                return null;
            }

            EnsureFileHasContent(
                documentBack,
                nameof(SubmitGuideVerificationRequestDto.DocumentBack),
                "Back evidence is required for this document type.");
        }

        EnsureFileHasContent(
            documentBack,
            nameof(SubmitGuideVerificationRequestDto.DocumentBack),
            "Back evidence must not be empty.");

        await using var content = documentBack!.OpenReadStream();
        return await privateDocumentStorage.UploadAsync(
            content,
            documentBack.FileName,
            documentBack.ContentType,
            cancellationToken);
    }

    public async Task<UploadedGuideVerificationEvidence> UploadAsync(
        IdentityDocumentType documentType,
        IFormFile? documentFront,
        IFormFile? documentBack,
        CancellationToken cancellationToken = default)
    {
        var front = await UploadFrontAsync(
            documentFront,
            cancellationToken);

        try
        {
            var back = await UploadBackAsync(
                documentType,
                documentBack,
                cancellationToken);

            return new UploadedGuideVerificationEvidence(
                front.StorageKey,
                back?.StorageKey);
        }
        catch
        {
            try
            {
                await privateDocumentStorage.DeleteAsync(
                    front.StorageKey,
                    CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
                await orphanedDocumentStore.EnqueueAsync(
                    front.StorageKey,
                    cleanupException.GetType().Name,
                    CancellationToken.None);
                logger.LogError(
                    "Verification evidence cleanup failed after back upload failure and was queued for retry. ExceptionType: {ExceptionType}",
                    cleanupException.GetType().Name);
            }

            throw;
        }
    }

    private static void EnsureFileHasContent(
        IFormFile? file,
        string field,
        string message)
    {
        if (file is not null && file.Length > 0)
        {
            return;
        }

        throw new VerificationSubmissionValidationException(
            new Dictionary<string, string[]>
            {
                [field] = [message]
            });
    }
}
