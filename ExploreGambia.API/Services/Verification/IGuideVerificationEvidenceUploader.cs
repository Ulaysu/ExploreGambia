using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Models.Domain;
using Microsoft.AspNetCore.Http;

namespace ExploreGambia.API.Services.Verification;

public interface IGuideVerificationEvidenceUploader
{
    Task<StoredDocumentResult> UploadFrontAsync(
        IFormFile? documentFront,
        CancellationToken cancellationToken = default);

    Task<StoredDocumentResult?> UploadBackAsync(
        IdentityDocumentType documentType,
        IFormFile? documentBack,
        CancellationToken cancellationToken = default);
}
