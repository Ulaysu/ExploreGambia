using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationResubmissionTests
{
    [Theory]
    [InlineData(VerificationStatus.Rejected)]
    [InlineData(VerificationStatus.ReverificationRequired)]
    public async Task SubmitAsync_ResetsEligibleReviewedVerification(
        VerificationStatus originalStatus)
    {
        var verificationId = Guid.NewGuid();
        var previous = new ProviderVerification
        {
            ProviderVerificationId = verificationId,
            Status = originalStatus,
            DocumentType = "Passport",
            IssuingCountry = "SN",
            MaskedDocumentNumber = "****OLD",
            DocumentExpiryDate = new DateOnly(2026, 12, 1),
            SubmittedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            ReviewedAt = new DateTime(2025, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            ReviewedByUserId = "reviewer",
            ReviewReason = "Prior decision",
            EvidenceDeletionStatus = EvidenceDeletionStatus.Completed,
            EvidenceDeletionAttempts = 3,
            EvidenceDeletedAt = new DateTime(2025, 1, 3, 0, 0, 0, DateTimeKind.Utc),
            LastEvidenceDeletionAttemptAt =
                new DateTime(2025, 1, 3, 0, 0, 0, DateTimeKind.Utc),
            LastEvidenceDeletionError = "old cleanup detail"
        };
        await using var harness =
            await VerificationServiceTestHarness.CreateAsync(previous);
        harness.ArrangeEvidence("new/front");

        var response = await harness.CreateService().SubmitAsync(
            "guide-user",
            new SubmitGuideVerificationRequestDto
            {
                DocumentType = "Passport",
                IssuingCountry = "GM",
                DocumentNumberLastFour = "9876",
                DocumentExpiryDate = new DateOnly(2028, 1, 1)
            });

        harness.DbContext.ChangeTracker.Clear();
        var stored = await harness.DbContext.ProviderVerifications.SingleAsync();
        Assert.Equal(verificationId, stored.ProviderVerificationId);
        Assert.Equal(VerificationStatus.PendingReview, stored.Status);
        Assert.Equal("new/front", stored.TemporaryDocumentFrontKey);
        Assert.Null(stored.TemporaryDocumentBackKey);
        Assert.Equal("****9876", stored.MaskedDocumentNumber);
        Assert.Null(stored.ReviewedAt);
        Assert.Null(stored.ReviewedByUserId);
        Assert.Null(stored.ReviewReason);
        Assert.Equal(EvidenceDeletionStatus.Pending, stored.EvidenceDeletionStatus);
        Assert.Equal(0, stored.EvidenceDeletionAttempts);
        Assert.Null(stored.EvidenceDeletedAt);
        Assert.Null(stored.LastEvidenceDeletionAttemptAt);
        Assert.Null(stored.LastEvidenceDeletionError);
        Assert.Equal(verificationId, response.VerificationId);
    }
}
