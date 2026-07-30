using ExploreGambia.API.Models.PrivateDocuments;
using Microsoft.AspNetCore.Http;

namespace ExploreGambia.API.Services.Verification;

public interface IGuideVerificationEvidenceUploader
{
    Task<StoredDocumentResult> UploadFrontAsync(
        IFormFile? documentFront,
        CancellationToken cancellationToken = default);
}
