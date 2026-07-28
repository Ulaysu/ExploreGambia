using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using Microsoft.Extensions.Logging;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentObservabilityTests
{
    private const string SecretKey = "provider/2026/07/secret-key";

    [Fact]
    public async Task SuccessfulOperations_LogOnlySafeStructuredMetadata()
    {
        var logger = new RecordingLogger<ObservedPrivateDocumentStorage>();
        var storage = new ObservedPrivateDocumentStorage(
            new FakeStorage(),
            PrivateDocumentStorageProvider.Cloudinary,
            logger);
        await using var upload = new MemoryStream([0xFF, 0xD8, 0xFF]);

        await storage.UploadAsync(
            upload, "alice-passport.jpg", "image/jpeg");
        await using var read = await storage.OpenReadAsync(SecretKey);
        await storage.DeleteAsync(SecretKey);

        var text = string.Join(Environment.NewLine, logger.Messages);
        Assert.Contains("upload success", text);
        Assert.Contains("read success", text);
        Assert.Contains("delete success", text);
        Assert.Contains("Cloudinary", text);
        Assert.Contains(
            ObservedPrivateDocumentStorage.HashStorageKey(SecretKey),
            text);
        Assert.DoesNotContain(SecretKey, text);
        Assert.DoesNotContain("alice-passport.jpg", text);
    }

    [Fact]
    public async Task ValidationFailure_RecordsSafeCategoryWithoutInput()
    {
        var logger = new RecordingLogger<ObservedPrivateDocumentStorage>();
        var storage = new ObservedPrivateDocumentStorage(
            new FakeStorage
            {
                UploadException = new DocumentValidationException(
                    DocumentValidationException.SafeMessage)
            },
            PrivateDocumentStorageProvider.Cloudinary,
            logger);
        await using var content = new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes("sensitive document bytes"));

        await Assert.ThrowsAsync<DocumentValidationException>(
            () => storage.UploadAsync(
                content, "secret-name.jpg", "image/jpeg"));

        var text = string.Join(' ', logger.Messages);
        Assert.Contains("validation_failed", text);
        Assert.DoesNotContain("secret-name", text);
        Assert.DoesNotContain("sensitive document bytes", text);
    }

    [Fact]
    public async Task ProviderFailures_DoNotLogExceptionPayloadUrlsOrCredentials()
    {
        const string sensitive =
            "api_secret=credential https://signed.example provider-body";
        var logger = new RecordingLogger<ObservedPrivateDocumentStorage>();
        var storage = new ObservedPrivateDocumentStorage(
            new FakeStorage
            {
                ReadException = new DocumentStorageException(
                    new Exception(sensitive))
            },
            PrivateDocumentStorageProvider.Cloudinary,
            logger);

        await Assert.ThrowsAsync<DocumentStorageException>(
            () => storage.OpenReadAsync(SecretKey));

        var text = string.Join(' ', logger.Messages);
        Assert.Contains("read failed", text);
        Assert.DoesNotContain("credential", text);
        Assert.DoesNotContain("signed.example", text);
        Assert.DoesNotContain("provider-body", text);
        Assert.DoesNotContain(SecretKey, text);
    }

    [Fact]
    public async Task MissingRead_RecordsNotFoundWithoutRawKey()
    {
        var logger = new RecordingLogger<ObservedPrivateDocumentStorage>();
        var storage = new ObservedPrivateDocumentStorage(
            new FakeStorage { ReadException = new DocumentNotFoundException() },
            PrivateDocumentStorageProvider.Local,
            logger);

        await Assert.ThrowsAsync<DocumentNotFoundException>(
            () => storage.OpenReadAsync(SecretKey));

        var text = string.Join(' ', logger.Messages);
        Assert.Contains("not_found", text);
        Assert.DoesNotContain(SecretKey, text);
    }

    [Fact]
    public async Task IdempotentMissingDelete_RecordsDistinctOutcome()
    {
        var logger = new RecordingLogger<ObservedPrivateDocumentStorage>();
        var storage = new ObservedPrivateDocumentStorage(
            new FakeStorage { DeleteWasMissing = true },
            PrivateDocumentStorageProvider.Cloudinary,
            logger);

        await storage.DeleteAsync(SecretKey);

        Assert.Contains(
            logger.Messages,
            message => message.Contains(
                "not_found_idempotent", StringComparison.Ordinal));
    }

    private sealed class FakeStorage
        : IPrivateDocumentStorage, IPrivateDocumentStorageDeleteOutcome
    {
        public Exception? UploadException { get; init; }
        public Exception? ReadException { get; init; }
        public bool DeleteWasMissing { get; init; }

        public Task<StoredDocumentResult> UploadAsync(
            Stream content,
            string originalFileName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            if (UploadException is not null) throw UploadException;
            return Task.FromResult(
                new StoredDocumentResult(SecretKey, contentType, content.Length));
        }

        public Task<StoredDocumentReadResult> OpenReadAsync(
            string storageKey,
            CancellationToken cancellationToken = default)
        {
            if (ReadException is not null) throw ReadException;
            return Task.FromResult(
                new StoredDocumentReadResult(
                    new MemoryStream([1, 2, 3]), "image/jpeg", 3));
        }

        public Task DeleteAsync(
            string storageKey,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> DeleteWithOutcomeAsync(
            string storageKey,
            CancellationToken cancellationToken) =>
            Task.FromResult(DeleteWasMissing);
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}
