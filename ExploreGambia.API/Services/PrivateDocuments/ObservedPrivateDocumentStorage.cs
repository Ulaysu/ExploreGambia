using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.PrivateDocuments;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using System.Text;

namespace ExploreGambia.API.Services.PrivateDocuments;

internal sealed class ObservedPrivateDocumentStorage(
    IPrivateDocumentStorage inner,
    PrivateDocumentStorageProvider provider,
    ILogger<ObservedPrivateDocumentStorage> logger)
    : IPrivateDocumentStorage
{
    private static readonly Meter Meter =
        new("ExploreGambia.PrivateDocuments", "1.0.0");
    private static readonly Counter<long> Operations =
        Meter.CreateCounter<long>("private_document.operations");
    private static readonly Histogram<double> Duration =
        Meter.CreateHistogram<double>("private_document.duration", "ms");

    internal IPrivateDocumentStorage Inner { get; } = inner;

    public async Task<StoredDocumentResult> UploadAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await Inner.UploadAsync(
                content, originalFileName, contentType, cancellationToken);
            Record("upload", "success", started);
            logger.LogInformation(
                "Private document {Operation} {Outcome} in {DurationMs} ms; " +
                "Provider={Provider}, SizeBytes={SizeBytes}, ContentType={ContentType}",
                "upload", "success", Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                provider, result.SizeBytes, result.ContentType);
            return result;
        }
        catch (DocumentValidationException)
        {
            Record("upload", "validation_failed", started);
            LogFailure("upload", "validation_failed", started);
            throw;
        }
        catch
        {
            Record("upload", "failed", started);
            LogFailure("upload", "failed", started);
            throw;
        }
    }

    public async Task<StoredDocumentReadResult> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        var reference = HashStorageKey(storageKey);
        try
        {
            var result = await Inner.OpenReadAsync(storageKey, cancellationToken);
            Record("read", "success", started);
            logger.LogInformation(
                "Private document {Operation} {Outcome} in {DurationMs} ms; " +
                "Provider={Provider}, DocumentRef={DocumentRef}, " +
                "SizeBytes={SizeBytes}, ContentType={ContentType}",
                "read", "success", Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                provider, reference, result.SizeBytes, result.ContentType);
            return result;
        }
        catch (DocumentNotFoundException)
        {
            Record("read", "not_found", started);
            LogFailure("read", "not_found", started, reference);
            throw;
        }
        catch
        {
            Record("read", "failed", started);
            LogFailure("read", "failed", started, reference);
            throw;
        }
    }

    public async Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var started = Stopwatch.GetTimestamp();
        var reference = HashStorageKey(storageKey);
        try
        {
            var missing = Inner is IPrivateDocumentStorageDeleteOutcome diagnostics &&
                await diagnostics.DeleteWithOutcomeAsync(
                    storageKey, cancellationToken);
            if (Inner is not IPrivateDocumentStorageDeleteOutcome)
            {
                await Inner.DeleteAsync(storageKey, cancellationToken);
            }
            var outcome = missing ? "not_found_idempotent" : "success";
            Record("delete", outcome, started);
            logger.LogInformation(
                "Private document {Operation} {Outcome} in {DurationMs} ms; " +
                "Provider={Provider}, DocumentRef={DocumentRef}",
                "delete", outcome, Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                provider, reference);
        }
        catch
        {
            Record("delete", "failed", started);
            LogFailure("delete", "failed", started, reference);
            throw;
        }
    }

    internal static string HashStorageKey(string storageKey)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(storageKey));
        return Convert.ToHexString(hash.AsSpan(0, 6));
    }

    private void Record(string operation, string outcome, long started)
    {
        var tags = new TagList
        {
            { "operation", operation },
            { "outcome", outcome },
            { "provider", provider.ToString() }
        };
        Operations.Add(1, tags);
        Duration.Record(
            Stopwatch.GetElapsedTime(started).TotalMilliseconds,
            tags);
    }

    private void LogFailure(
        string operation,
        string outcome,
        long started,
        string? reference = null)
    {
        logger.LogWarning(
            "Private document {Operation} {Outcome} in {DurationMs} ms; " +
            "Provider={Provider}, DocumentRef={DocumentRef}",
            operation, outcome, Stopwatch.GetElapsedTime(started).TotalMilliseconds,
            provider, reference);
    }
}

internal interface IPrivateDocumentStorageDeleteOutcome
{
    Task<bool> DeleteWithOutcomeAsync(
        string storageKey,
        CancellationToken cancellationToken);
}
