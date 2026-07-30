namespace ExploreGambia.API.Exceptions.Verification;

public sealed class VerificationSubmissionConflictException : Exception
{
    public VerificationSubmissionConflictException(
        VerificationSubmissionConflictReason reason)
        : base(GetSafeMessage(reason))
    {
        Reason = reason;
    }

    public VerificationSubmissionConflictReason Reason { get; }

    private static string GetSafeMessage(
        VerificationSubmissionConflictReason reason) =>
        reason switch
        {
            VerificationSubmissionConflictReason.AlreadyPending =>
                "A verification submission is already awaiting review.",
            VerificationSubmissionConflictReason.AlreadyApproved =>
                "The current verification cannot be replaced through this endpoint.",
            VerificationSubmissionConflictReason.EvidenceCleanupPending =>
                "A new submission cannot be accepted until previous evidence cleanup is complete.",
            VerificationSubmissionConflictReason.ConcurrentSubmission =>
                "Another verification submission was accepted first.",
            _ => throw new ArgumentOutOfRangeException(
                nameof(reason),
                reason,
                "Unsupported verification submission conflict reason.")
        };
}
