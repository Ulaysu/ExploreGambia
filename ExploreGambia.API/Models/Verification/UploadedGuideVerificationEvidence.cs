namespace ExploreGambia.API.Models.Verification;

public sealed record UploadedGuideVerificationEvidence(
    string FrontStorageKey,
    string? BackStorageKey);
