using System.Text.Json;
using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentExceptionMappingTests
{
    public static TheoryData<Exception, int, string, string, string>
        ExceptionMappings => new()
        {
            {
                new DocumentValidationException(
                    "SECRET_VALIDATION_DETAIL"),
                StatusCodes.Status400BadRequest,
                "document_validation_failed",
                DocumentValidationException.SafeMessage,
                "SECRET_VALIDATION_DETAIL"
            },
            {
                new DocumentNotFoundException(
                    new InvalidOperationException("SECRET_STORAGE_KEY")),
                StatusCodes.Status404NotFound,
                "document_not_found",
                DocumentNotFoundException.SafeMessage,
                "SECRET_STORAGE_KEY"
            },
            {
                new DocumentStorageException(
                    new InvalidOperationException(
                        "https://provider.example/private?signature=SECRET")),
                StatusCodes.Status503ServiceUnavailable,
                "document_storage_unavailable",
                DocumentStorageException.SafeMessage,
                "SECRET"
            },
            {
                new DocumentConfigurationException(
                    new InvalidOperationException("API_SECRET=SECRET")),
                StatusCodes.Status500InternalServerError,
                "document_storage_configuration_error",
                "Private document storage is unavailable.",
                "SECRET"
            }
        };

    [Theory]
    [MemberData(nameof(ExceptionMappings))]
    public async Task InvokeAsync_MapsDocumentExceptionWithoutSensitiveDetails(
        Exception exception,
        int expectedStatus,
        string expectedCode,
        string expectedMessage,
        string sensitiveValue)
    {
        var logger = new RecordingLogger<GlobalExceptionHandler>();
        var middleware = new GlobalExceptionHandler(
            logger,
            _ => throw exception);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(
            context.Response.Body);
        var root = document.RootElement;

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        Assert.StartsWith(
            "application/json",
            context.Response.ContentType,
            StringComparison.OrdinalIgnoreCase);
        Assert.Equal(expectedCode, root.GetProperty("code").GetString());
        Assert.Equal(
            expectedMessage,
            root.GetProperty("message").GetString());
        Assert.Equal(
            JsonValueKind.Array,
            root.GetProperty("details").ValueKind);
        Assert.NotEqual(
            Guid.Empty,
            root.GetProperty("errorId").GetGuid());

        var responseBody = root.GetRawText();
        Assert.DoesNotContain(
            sensitiveValue,
            responseBody,
            StringComparison.OrdinalIgnoreCase);
        Assert.All(
            logger.Entries,
            entry =>
            {
                Assert.DoesNotContain(
                    sensitiveValue,
                    entry.Message,
                    StringComparison.OrdinalIgnoreCase);
                Assert.Null(entry.Exception);
            });
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(
                new LogEntry(
                    logLevel,
                    formatter(state, exception),
                    exception));
        }
    }

    private sealed record LogEntry(
        LogLevel Level,
        string Message,
        Exception? Exception);
}
