namespace ExploreGambia.API.Exceptions.Verification;

public enum VerificationSubmissionConflictReason
{
    AlreadyPending,
    AlreadyApproved,
    EvidenceCleanupPending,
    ConcurrentSubmission
}
