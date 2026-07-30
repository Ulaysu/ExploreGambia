using ExploreGambia.API.Models.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationPersistenceFailureTests
{
    [Fact]
    public async Task SubmitAsync_DeletesAllNewEvidenceWhenSaveFails()
    {
        var interceptor = new FailingSaveChangesInterceptor();
        await using var harness =
            await VerificationServiceTestHarness.CreateAsync(
                saveChangesInterceptor: interceptor);
        harness.ArrangeEvidence("front-key", "back-key");
        harness.Storage.Setup(value => value.DeleteAsync(
                "back-key",
                CancellationToken.None))
            .ThrowsAsync(new IOException("one cleanup failed"));
        interceptor.Enabled = true;

        var failure = await Assert.ThrowsAsync<DbUpdateException>(
            () => harness.CreateService().SubmitAsync(
                "guide-user",
                new SubmitGuideVerificationRequestDto
                {
                    DocumentType = "NationalId",
                    IssuingCountry = "GM",
                    DocumentExpiryDate = new DateOnly(2027, 1, 1)
                }));

        Assert.Equal("simulated persistence failure", failure.Message);
        harness.Storage.Verify(
            value => value.DeleteAsync(
                "back-key",
                CancellationToken.None),
            Times.Once);
        harness.Storage.Verify(
            value => value.DeleteAsync(
                "front-key",
                CancellationToken.None),
            Times.Once);
        harness.OrphanStore.Verify(
            value => value.EnqueueAsync(
                "back-key",
                nameof(IOException),
                CancellationToken.None),
            Times.Once);
    }

    private sealed class FailingSaveChangesInterceptor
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
                throw new DbUpdateException(
                    "simulated persistence failure");
            }

            return base.SavingChangesAsync(
                eventData,
                result,
                cancellationToken);
        }
    }
}
