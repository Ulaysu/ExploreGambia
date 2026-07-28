using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Validation;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class ValidationPrecedesProviderTests
{
    [Fact]
    public async Task UploadAsync_WhenValidationFails_DoesNotInvokeProvider()
    {
        var provider = new RecordingStorage();
        var storage = new ValidatingPrivateDocumentStorage(
            new RejectingValidator(),
            provider);

        await Assert.ThrowsAsync<DocumentValidationException>(
            () => storage.UploadAsync(
                new MemoryStream([1]),
                "malware.exe",
                "application/octet-stream"));

        Assert.Equal(0, provider.UploadCalls);
    }

    private sealed class RejectingValidator : IPrivateDocumentValidator
    {
        public ValueTask<ValidatedPrivateDocument> ValidateAsync(
            Stream? content,
            string? originalFileName,
            string? contentType,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromException<ValidatedPrivateDocument>(
                new DocumentValidationException("Rejected."));
    }

    private sealed class RecordingStorage : IPrivateDocumentStorage
    {
        public int UploadCalls { get; private set; }

        public Task<StoredDocumentResult> UploadAsync(
            Stream content,
            string originalFileName,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            UploadCalls++;
            return Task.FromResult(
                new StoredDocumentResult("key", contentType, 1));
        }

        public Task<StoredDocumentReadResult> OpenReadAsync(
            string storageKey,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task DeleteAsync(
            string storageKey,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
