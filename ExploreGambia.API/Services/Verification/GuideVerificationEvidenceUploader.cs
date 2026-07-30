using ExploreGambia.API.Exceptions.Verification;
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
