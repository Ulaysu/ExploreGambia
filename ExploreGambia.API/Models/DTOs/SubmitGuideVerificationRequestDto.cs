using Microsoft.AspNetCore.Http;

namespace ExploreGambia.API.Models.DTOs;

/// <summary>
/// Describes identity evidence submitted by the currently authenticated Guide.
/// Guide identity and verification workflow fields are intentionally controlled
/// by the server and are not part of this request.
/// </summary>
public sealed class SubmitGuideVerificationRequestDto
{
    public string DocumentType { get; init; } = string.Empty;

    public string IssuingCountry { get; init; } = string.Empty;

    public string? DocumentNumberLastFour { get; init; }

    public DateOnly DocumentExpiryDate { get; init; }

    public IFormFile? DocumentFront { get; init; }

    public IFormFile? DocumentBack { get; init; }
}
