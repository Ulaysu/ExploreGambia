using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationConcurrencyTests
{
    [Fact]
    public async Task SubmitAsync_MapsConcurrencyLossAndCleansEvidence()
    {
        var interceptor = new ConcurrencyFailureInterceptor();
        await using var harness =
            await VerificationServiceTestHarness.CreateAsync(
                saveChangesInterceptor: interceptor);
        harness.ArrangeEvidence("loser/front", "loser/back");
        interceptor.Enabled = true;

        var exception = await Assert.ThrowsAsync<
            VerificationSubmissionConflictException>(
            () => harness.CreateService().SubmitAsync(
                "guide-user",
                new SubmitGuideVerificationRequestDto
                {
                    DocumentType = "NationalId",
                    IssuingCountry = "GM",
                    DocumentExpiryDate = new DateOnly(2027, 1, 1)
                }));

        Assert.Equal(
            VerificationSubmissionConflictReason.ConcurrentSubmission,
            exception.Reason);
        Assert.DoesNotContain("loser", exception.Message);
        harness.Storage.Verify(
            value => value.DeleteAsync(
                "loser/back",
                CancellationToken.None),
            Times.Once);
        harness.Storage.Verify(
            value => value.DeleteAsync(
                "loser/front",
                CancellationToken.None),
            Times.Once);
    }

    private sealed class ConcurrencyFailureInterceptor
        : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Enabled)
            {
                throw new DbUpdateConcurrencyException(
                    "simulated concurrency loss");
            }

            return base.SavingChangesAsync(
                eventData,
                result,
                cancellationToken);
        }
    }
}
