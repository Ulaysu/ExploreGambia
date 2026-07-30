using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Services.Verification;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationSubmissionValidatorTests
{
    private static readonly DateTimeOffset CurrentUtc =
        new(2026, 7, 30, 23, 59, 0, TimeSpan.Zero);

    private readonly GuideVerificationSubmissionValidator validator =
        new(new FixedTimeProvider(CurrentUtc));

    [Theory]
    [InlineData("NationalId", IdentityDocumentType.NationalId)]
    [InlineData("passport", IdentityDocumentType.Passport)]
    [InlineData(" DriversLicence ", IdentityDocumentType.DriversLicence)]
    public void Validate_AcceptsOnlyCanonicalSupportedDocumentTypes(
        string value,
        IdentityDocumentType expected)
    {
        var result = validator.Validate(ValidRequest(documentType: value));

        Assert.Equal(expected, result.DocumentType);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("ResidencePermit")]
    public void Validate_RejectsUnsupportedDocumentType(string value)
    {
        var exception = Assert.Throws<VerificationSubmissionValidationException>(
            () => validator.Validate(ValidRequest(documentType: value)));

        Assert.Contains("DocumentType", exception.Errors.Keys);
    }

    [Fact]
    public void Validate_NormalizesCountryAndMasksSuffix()
    {
        var result = validator.Validate(ValidRequest(
            issuingCountry: " gm ",
            documentNumberLastFour: " a9z2 "));

        Assert.Equal("GM", result.IssuingCountry);
        Assert.Equal("****A9Z2", result.MaskedDocumentNumber);
    }

    [Theory]
    [InlineData("G")]
    [InlineData("GMB")]
    [InlineData("G1")]
    [InlineData("éG")]
    [InlineData("AA")]
    [InlineData("ZZ")]
    public void Validate_RejectsInvalidCountry(string value)
    {
        var exception = Assert.Throws<VerificationSubmissionValidationException>(
            () => validator.Validate(ValidRequest(issuingCountry: value)));

        Assert.Contains("IssuingCountry", exception.Errors.Keys);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("12-4")]
    [InlineData("é123")]
    public void Validate_RejectsUnsafeDocumentSuffix(string value)
    {
        var exception = Assert.Throws<VerificationSubmissionValidationException>(
            () => validator.Validate(ValidRequest(
                documentNumberLastFour: value)));

        Assert.Contains("DocumentNumberLastFour", exception.Errors.Keys);
        Assert.DoesNotContain(value, exception.Message);
    }

    [Fact]
    public void Validate_AcceptsMissingDocumentSuffix()
    {
        var result = validator.Validate(ValidRequest(
            documentNumberLastFour: " "));

        Assert.Null(result.MaskedDocumentNumber);
    }

    [Theory]
    [InlineData("2026-07-29")]
    [InlineData("2026-07-30")]
    public void Validate_RejectsExpiryThatIsNotAfterCurrentUtcDate(
        string value)
    {
        var exception = Assert.Throws<VerificationSubmissionValidationException>(
            () => validator.Validate(ValidRequest(
                documentExpiryDate: DateOnly.Parse(value))));

        Assert.Contains("DocumentExpiryDate", exception.Errors.Keys);
    }

    [Fact]
    public void Validate_AcceptsExpiryAfterCurrentUtcDate()
    {
        var result = validator.Validate(ValidRequest());

        Assert.Equal(new DateOnly(2026, 7, 31), result.DocumentExpiryDate);
    }

    private static SubmitGuideVerificationRequestDto ValidRequest(
        string documentType = "Passport",
        string issuingCountry = "GM",
        string? documentNumberLastFour = "1234",
        DateOnly? documentExpiryDate = null) =>
        new()
        {
            DocumentType = documentType,
            IssuingCountry = issuingCountry,
            DocumentNumberLastFour = documentNumberLastFour,
            DocumentExpiryDate = documentExpiryDate ??
                new DateOnly(2026, 7, 31)
        };

    private sealed class FixedTimeProvider(DateTimeOffset value)
        : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
