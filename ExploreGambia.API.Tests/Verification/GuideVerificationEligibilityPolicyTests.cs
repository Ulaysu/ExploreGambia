using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Services.Verification;

namespace ExploreGambia.API.Tests.Verification;

public sealed class GuideVerificationEligibilityPolicyTests
{
    private readonly GuideVerificationEligibilityPolicy policy = new();

    [Fact]
    public void EnsureCanSubmit_AllowsMissingVerification()
    {
        policy.EnsureCanSubmit(null);
    }

    [Theory]
    [InlineData(VerificationStatus.NotStarted)]
    [InlineData(VerificationStatus.Rejected)]
    [InlineData(VerificationStatus.ReverificationRequired)]
    public void EnsureCanSubmit_AllowsEligibleStatusWithoutEvidence(
        VerificationStatus status)
    {
        policy.EnsureCanSubmit(new ProviderVerification
        {
            Status = status
        });
    }

    [Theory]
    [InlineData(VerificationStatus.NotStarted)]
    [InlineData(VerificationStatus.Rejected)]
    [InlineData(VerificationStatus.ReverificationRequired)]
    public void EnsureCanSubmit_AllowsRetainedKeysOnlyAfterCleanupCompleted(
        VerificationStatus status)
    {
        policy.EnsureCanSubmit(new ProviderVerification
        {
            Status = status,
            TemporaryDocumentFrontKey = "opaque-key",
            EvidenceDeletionStatus = EvidenceDeletionStatus.Completed
        });
    }

    [Theory]
    [InlineData(EvidenceDeletionStatus.NotRequired)]
    [InlineData(EvidenceDeletionStatus.Pending)]
    [InlineData(EvidenceDeletionStatus.Failed)]
    public void EnsureCanSubmit_BlocksUnresolvedRetainedEvidence(
        EvidenceDeletionStatus deletionStatus)
    {
        var exception = Assert.Throws<
            VerificationSubmissionConflictException>(
            () => policy.EnsureCanSubmit(new ProviderVerification
            {
                Status = VerificationStatus.Rejected,
                TemporaryDocumentBackKey = "opaque-key",
                EvidenceDeletionStatus = deletionStatus
            }));

        Assert.Equal(
            VerificationSubmissionConflictReason.EvidenceCleanupPending,
            exception.Reason);
        Assert.DoesNotContain("opaque-key", exception.Message);
    }

    [Fact]
    public void EnsureCanSubmit_BlocksPendingReview()
    {
        var exception = Assert.Throws<
            VerificationSubmissionConflictException>(
            () => policy.EnsureCanSubmit(new ProviderVerification
            {
                Status = VerificationStatus.PendingReview
            }));

        Assert.Equal(
            VerificationSubmissionConflictReason.AlreadyPending,
            exception.Reason);
    }

    [Fact]
    public void EnsureCanSubmit_BlocksApproved()
    {
        var exception = Assert.Throws<
            VerificationSubmissionConflictException>(
            () => policy.EnsureCanSubmit(new ProviderVerification
            {
                Status = VerificationStatus.Approved
            }));

        Assert.Equal(
            VerificationSubmissionConflictReason.AlreadyApproved,
            exception.Reason);
    }

    [Fact]
    public void EnsureCanSubmit_RejectsUnknownPersistedStatus()
    {
        Assert.Throws<InvalidOperationException>(
            () => policy.EnsureCanSubmit(new ProviderVerification
            {
                Status = (VerificationStatus)999
            }));
    }
}
