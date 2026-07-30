using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Models.Verification;

namespace ExploreGambia.API.Services.Verification;

public sealed class GuideVerificationSubmissionValidator
    : IGuideVerificationSubmissionValidator
{
    private readonly TimeProvider timeProvider;

    public GuideVerificationSubmissionValidator(TimeProvider timeProvider)
    {
        this.timeProvider = timeProvider;
    }

    public ValidatedGuideVerificationMetadata Validate(
        SubmitGuideVerificationRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new Dictionary<string, List<string>>(
            StringComparer.Ordinal);

        if (!IdentityDocumentPolicy.TryParse(
                request.DocumentType,
                out var documentType))
        {
            AddError(
                errors,
                nameof(request.DocumentType),
                "Document type is not supported.");
        }

        var issuingCountry = NormalizeIssuingCountry(
            request.IssuingCountry,
            errors);
        var maskedDocumentNumber = NormalizeAndMaskDocumentNumberLastFour(
            request.DocumentNumberLastFour,
            errors);

        if (request.DocumentExpiryDate <= GetCurrentUtcDate())
        {
            AddError(
                errors,
                nameof(request.DocumentExpiryDate),
                "Document expiry date must be later than the current UTC date.");
        }

        if (errors.Count > 0)
        {
            throw new VerificationSubmissionValidationException(
                errors.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.ToArray(),
                    StringComparer.Ordinal));
        }

        return new ValidatedGuideVerificationMetadata(
            documentType,
            issuingCountry!,
            maskedDocumentNumber,
            request.DocumentExpiryDate);
    }

    internal DateOnly GetCurrentUtcDate() =>
        DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private static string? NormalizeIssuingCountry(
        string? value,
        Dictionary<string, List<string>> errors)
    {
        var normalized = value?.Trim().ToUpperInvariant();

        if (normalized is not { Length: 2 } ||
            normalized.Any(character => character is < 'A' or > 'Z') ||
            !Iso3166Alpha2CountryCodes.Contains(normalized))
        {
            AddError(
                errors,
                nameof(SubmitGuideVerificationRequestDto.IssuingCountry),
                "Issuing country must be a two-letter ISO country code.");
            return null;
        }

        return normalized;
    }

    private static string? NormalizeAndMaskDocumentNumberLastFour(
        string? value,
        Dictionary<string, List<string>> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().ToUpperInvariant();
        if (normalized.Length > 4 ||
            normalized.Any(character =>
                character is not (>= 'A' and <= 'Z') and
                    not (>= '0' and <= '9')))
        {
            AddError(
                errors,
                nameof(SubmitGuideVerificationRequestDto.DocumentNumberLastFour),
                "Document number suffix must contain at most four letters or digits.");
            return null;
        }

        return $"****{normalized}";
    }

    private static void AddError(
        Dictionary<string, List<string>> errors,
        string field,
        string message)
    {
        if (!errors.TryGetValue(field, out var fieldErrors))
        {
            fieldErrors = [];
            errors[field] = fieldErrors;
        }

        fieldErrors.Add(message);
    }
}
