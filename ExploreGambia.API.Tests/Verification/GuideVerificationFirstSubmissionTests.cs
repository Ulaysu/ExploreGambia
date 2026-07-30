using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationFirstSubmissionTests
{
    [Fact]
    public async Task SubmitAsync_CreatesPendingVerificationForCurrentGuide()
    {
        await using var harness =
            await VerificationServiceTestHarness.CreateAsync();
        harness.ArrangeEvidence("private/front", "private/back");

        var response = await harness.CreateService().SubmitAsync(
            "guide-user",
            new SubmitGuideVerificationRequestDto
            {
                DocumentType = "NationalId",
                IssuingCountry = " gm ",
                DocumentNumberLastFour = "a123",
                DocumentExpiryDate = new DateOnly(2027, 1, 1)
            });

        harness.DbContext.ChangeTracker.Clear();
        var stored = await harness.DbContext.ProviderVerifications.SingleAsync();
        Assert.Equal(harness.Guide.TourGuideId, stored.TourGuideId);
        Assert.Equal(VerificationStatus.PendingReview, stored.Status);
        Assert.Equal("NationalId", stored.DocumentType);
        Assert.Equal("GM", stored.IssuingCountry);
        Assert.Equal("****A123", stored.MaskedDocumentNumber);
        Assert.Equal("private/front", stored.TemporaryDocumentFrontKey);
        Assert.Equal("private/back", stored.TemporaryDocumentBackKey);
        Assert.Equal(EvidenceDeletionStatus.Pending, stored.EvidenceDeletionStatus);
        Assert.Equal(harness.Now.UtcDateTime, stored.SubmittedAt);

        Assert.Equal(stored.ProviderVerificationId, response.VerificationId);
        Assert.Equal("PendingReview", response.Status);
        Assert.Equal("NationalId", response.DocumentType);
        Assert.Equal("GM", response.IssuingCountry);
        Assert.Equal(new DateOnly(2027, 1, 1), response.DocumentExpiryDate);
        Assert.Equal(harness.Now.UtcDateTime, response.SubmittedAt);
    }

    [Fact]
    public async Task SubmitAsync_RejectsUserWithoutGuideBeforeUpload()
    {
        await using var harness =
            await VerificationServiceTestHarness.CreateAsync();
        harness.ArrangeEvidence("must-not-upload");

        await Assert.ThrowsAsync<
            ExploreGambia.API.Exceptions.Verification.GuideProfileNotFoundException>(
            () => harness.CreateService().SubmitAsync(
                "another-user",
                ValidPassportRequest()));

        harness.Uploader.VerifyNoOtherCalls();
    }

    private static SubmitGuideVerificationRequestDto ValidPassportRequest() =>
        new()
        {
            DocumentType = "Passport",
            IssuingCountry = "GM",
            DocumentExpiryDate = new DateOnly(2027, 1, 1)
        };
}
