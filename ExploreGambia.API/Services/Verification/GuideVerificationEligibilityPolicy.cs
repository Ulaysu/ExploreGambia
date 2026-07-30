using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;

namespace ExploreGambia.API.Services.Verification;

public sealed class GuideVerificationEligibilityPolicy
    : IGuideVerificationEligibilityPolicy
{
    public void EnsureCanSubmit(ProviderVerification? verification)
    {
        if (verification is null)
        {
            return;
        }

        switch (verification.Status)
        {
            case VerificationStatus.NotStarted:
            case VerificationStatus.Rejected:
            case VerificationStatus.ReverificationRequired:
                EnsureOldEvidenceCleanupIsResolved(verification);
                return;
            case VerificationStatus.PendingReview:
                throw new VerificationSubmissionConflictException(
                    VerificationSubmissionConflictReason.AlreadyPending);
            case VerificationStatus.Approved:
                throw new VerificationSubmissionConflictException(
                    VerificationSubmissionConflictReason.AlreadyApproved);
            default:
                throw new InvalidOperationException(
                    "The stored verification status is invalid.");
        }
    }

    private static void EnsureOldEvidenceCleanupIsResolved(
        ProviderVerification verification)
    {
        var hasRetainedEvidence =
            !string.IsNullOrWhiteSpace(
                verification.TemporaryDocumentFrontKey) ||
            !string.IsNullOrWhiteSpace(
                verification.TemporaryDocumentBackKey);

        if (hasRetainedEvidence &&
            verification.EvidenceDeletionStatus !=
                EvidenceDeletionStatus.Completed)
        {
            throw new VerificationSubmissionConflictException(
                VerificationSubmissionConflictReason.EvidenceCleanupPending);
        }
    }
}
