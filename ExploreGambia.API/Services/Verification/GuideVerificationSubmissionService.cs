using ExploreGambia.API.Data;
using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Models.Verification;
using ExploreGambia.API.Services.PrivateDocuments;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ExploreGambia.API.Services.Verification;

public sealed class GuideVerificationSubmissionService(
    ExploreGambiaDbContext dbContext,
    IAuthenticatedGuideResolver authenticatedGuideResolver,
    IGuideVerificationEligibilityPolicy eligibilityPolicy,
    IGuideVerificationSubmissionValidator validator,
    IGuideVerificationEvidenceUploader evidenceUploader,
    IGuideVerificationRecordFactory recordFactory,
    IGuideVerificationSubmissionResponseMapper responseMapper,
    IPrivateDocumentStorage privateDocumentStorage,
    TimeProvider timeProvider,
    ILogger<GuideVerificationSubmissionService> logger)
    : IGuideVerificationSubmissionService
{
    public async Task<GuideVerificationSubmissionResponseDto> SubmitAsync(
        string authenticatedUserId,
        SubmitGuideVerificationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var guide = await authenticatedGuideResolver.ResolveAsync(
            authenticatedUserId,
            cancellationToken);
        eligibilityPolicy.EnsureCanSubmit(guide.Verification);

        var metadata = validator.Validate(request);
        var evidence = await evidenceUploader.UploadAsync(
            metadata.DocumentType,
            request.DocumentFront,
            request.DocumentBack,
            cancellationToken);

        ProviderVerification verification;
        try
        {
            verification = PrepareVerification(
                guide,
                metadata,
                evidence,
                timeProvider.GetUtcNow().UtcDateTime);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await DeleteNewEvidenceAsync(evidence);
            throw new VerificationSubmissionConflictException(
                VerificationSubmissionConflictReason.ConcurrentSubmission);
        }
        catch (DbUpdateException exception)
            when (IsUniqueConstraintViolation(exception))
        {
            await DeleteNewEvidenceAsync(evidence);
            throw new VerificationSubmissionConflictException(
                VerificationSubmissionConflictReason.ConcurrentSubmission);
        }
        catch
        {
            await DeleteNewEvidenceAsync(evidence);
            throw;
        }

        return responseMapper.Map(verification);
    }

    private ProviderVerification PrepareVerification(
        TourGuide guide,
        ValidatedGuideVerificationMetadata metadata,
        UploadedGuideVerificationEvidence evidence,
        DateTime submittedAtUtc)
    {
        if (guide.Verification is null)
        {
            var created = recordFactory.Create(
                guide,
                metadata,
                evidence.FrontStorageKey,
                evidence.BackStorageKey,
                submittedAtUtc);
            dbContext.ProviderVerifications.Add(created);
            return created;
        }

        var existing = guide.Verification;
        if (existing.Status == VerificationStatus.NotStarted)
        {
            recordFactory.UpdateNotStarted(
                existing,
                metadata,
                evidence.FrontStorageKey,
                evidence.BackStorageKey,
                submittedAtUtc);
        }
        else
        {
            recordFactory.ResetForResubmission(
                existing,
                metadata,
                evidence.FrontStorageKey,
                evidence.BackStorageKey,
                submittedAtUtc);
        }

        return existing;
    }

    private async Task DeleteNewEvidenceAsync(
        UploadedGuideVerificationEvidence evidence)
    {
        var storageKeys = new[]
        {
            evidence.BackStorageKey,
            evidence.FrontStorageKey
        };

        foreach (var storageKey in storageKeys)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
            {
                continue;
            }

            try
            {
                await privateDocumentStorage.DeleteAsync(
                    storageKey,
                    CancellationToken.None);
            }
            catch (Exception cleanupException)
            {
                logger.LogError(
                    "Verification evidence cleanup failed after persistence failure. ExceptionType: {ExceptionType}",
                    cleanupException.GetType().Name);
            }
        }
    }

    private static bool IsUniqueConstraintViolation(
        DbUpdateException exception)
    {
        for (Exception? current = exception;
             current is not null;
             current = current.InnerException)
        {
            if (current is PostgresException postgresException &&
                postgresException.SqlState ==
                    PostgresErrorCodes.UniqueViolation)
            {
                return true;
            }
        }

        return false;
    }
}
