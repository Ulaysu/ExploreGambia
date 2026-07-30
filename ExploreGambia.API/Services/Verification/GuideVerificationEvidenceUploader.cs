using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using Microsoft.AspNetCore.Http;

namespace ExploreGambia.API.Services.Verification;

public sealed class GuideVerificationEvidenceUploader(
    IPrivateDocumentStorage privateDocumentStorage)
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
