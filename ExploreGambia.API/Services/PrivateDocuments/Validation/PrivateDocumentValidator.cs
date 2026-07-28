using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;
using Microsoft.Extensions.Options;
using System.Buffers;

namespace ExploreGambia.API.Services.PrivateDocuments.Validation;

public sealed class PrivateDocumentValidator : IPrivateDocumentValidator
{
    private const int SignatureLength = 8;
    private readonly IPrivateDocumentFileNameValidator fileNameValidator;
    private readonly long maximumSizeBytes;
    private readonly HashSet<string> allowedContentTypes;

    public PrivateDocumentValidator(
        IPrivateDocumentFileNameValidator fileNameValidator,
        IOptions<PrivateDocumentStorageOptions> options)
    {
        ArgumentNullException.ThrowIfNull(fileNameValidator);
        ArgumentNullException.ThrowIfNull(options);

        var configuredOptions = options.Value;
        if (configuredOptions.MaxFileSizeBytes <= 0 ||
            configuredOptions.AllowedContentTypes is null ||
            configuredOptions.AllowedContentTypes.Length == 0)
        {
            throw new DocumentConfigurationException();
        }

        this.fileNameValidator = fileNameValidator;
        maximumSizeBytes = configuredOptions.MaxFileSizeBytes;
        allowedContentTypes = new HashSet<string>(
            configuredOptions.AllowedContentTypes,
            StringComparer.OrdinalIgnoreCase);
    }

    public async ValueTask<ValidatedPrivateDocument> ValidateAsync(
        Stream? content,
        string? originalFileName,
        string? contentType,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (content is null || !content.CanRead)
        {
            throw new DocumentValidationException(
                "The document content stream must be readable.");
        }

        fileNameValidator.Validate(originalFileName);
        var normalizedContentType = ValidateContentType(contentType);
        var originalPosition = GetPosition(content);
        MemoryStream? replayBuffer = content.CanSeek
            ? null
            : new MemoryStream(
                capacity: (int)Math.Min(maximumSizeBytes, 81_920));
        var replayOwnershipTransferred = false;

        try
        {
            var inspection = await InspectAsync(
                content,
                replayBuffer,
                cancellationToken);

            ValidateFormat(
                originalFileName!,
                normalizedContentType,
                inspection.Signature);

            if (content.CanSeek)
            {
                return new ValidatedPrivateDocument(
                    content,
                    normalizedContentType,
                    inspection.SizeBytes,
                    ownsContent: false);
            }

            replayBuffer!.Position = 0;
            replayOwnershipTransferred = true;
            return new ValidatedPrivateDocument(
                replayBuffer,
                normalizedContentType,
                inspection.SizeBytes,
                ownsContent: true);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DocumentValidationException)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is IOException or NotSupportedException)
        {
            throw new DocumentValidationException(
                "The document content stream could not be read.",
                exception);
        }
        finally
        {
            if (!replayOwnershipTransferred)
            {
                await DisposeReplayBufferAsync(replayBuffer);
            }

            RestorePosition(content, originalPosition);
        }
    }

    private string ValidateContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType) ||
            !allowedContentTypes.Contains(contentType) ||
            (!contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase) &&
             !contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase)))
        {
            throw new DocumentValidationException(
                "The document has an unsupported content type.");
        }

        return contentType.Equals(
            "image/jpeg",
            StringComparison.OrdinalIgnoreCase)
            ? "image/jpeg"
            : "image/png";
    }

    private async ValueTask<InspectionResult> InspectAsync(
        Stream content,
        MemoryStream? replayBuffer,
        CancellationToken cancellationToken)
    {
        var signature = new byte[SignatureLength];
        var buffer = ArrayPool<byte>.Shared.Rent(81_920);
        long totalBytes = 0;

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var remainingAllowedBytes = maximumSizeBytes - totalBytes;
                // Read at most one byte past the limit. That single byte is
                // sufficient to prove oversize input without unbounded work.
                var readLength = remainingAllowedBytes >= buffer.Length
                    ? buffer.Length
                    : checked((int)remainingAllowedBytes + 1);

                var bytesRead = await content.ReadAsync(
                    buffer.AsMemory(0, readLength),
                    cancellationToken);

                if (bytesRead == 0)
                {
                    break;
                }

                var signatureBytesNeeded = SignatureLength -
                    (int)Math.Min(totalBytes, SignatureLength);
                if (signatureBytesNeeded > 0)
                {
                    buffer.AsSpan(0, Math.Min(bytesRead, signatureBytesNeeded))
                        .CopyTo(signature.AsSpan((int)totalBytes));
                }

                if (replayBuffer is not null)
                {
                    await replayBuffer.WriteAsync(
                        buffer.AsMemory(0, bytesRead),
                        cancellationToken);
                }

                totalBytes += bytesRead;
                EnsureWithinMaximumSize(totalBytes);
            }

            EnsureNotEmpty(totalBytes);
            return new InspectionResult(signature, totalBytes);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static void EnsureNotEmpty(long inspectedSizeBytes)
    {
        // Do not trust Stream.Length: non-seekable streams do not expose it,
        // and custom seekable streams may report misleading metadata.
        if (inspectedSizeBytes == 0)
        {
            throw new DocumentValidationException(
                "The document must not be empty.");
        }
    }

    private void EnsureWithinMaximumSize(long inspectedSizeBytes)
    {
        if (inspectedSizeBytes > maximumSizeBytes)
        {
            throw new DocumentValidationException(
                "The document exceeds the maximum allowed size.");
        }
    }

    private static void ValidateFormat(
        string originalFileName,
        string contentType,
        byte[] signature)
    {
        var extension = Path.GetExtension(originalFileName);
        var detectedFormat = DetectFormat(signature);
        if (detectedFormat == DocumentFormat.Unknown)
        {
            throw new DocumentValidationException(
                "The document has an unsupported file signature.");
        }

        if (!FormatMetadataAgrees(
                detectedFormat,
                extension,
                contentType))
        {
            throw new DocumentValidationException(
                "The document format does not match its filename and content type.");
        }
    }

    private static bool FormatMetadataAgrees(
        DocumentFormat detectedFormat,
        string extension,
        string contentType)
    {
        return detectedFormat switch
        {
            DocumentFormat.Jpeg =>
                contentType == "image/jpeg" &&
                (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                 extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)),
            DocumentFormat.Png =>
                contentType == "image/png" &&
                extension.Equals(".png", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static DocumentFormat DetectFormat(byte[] signature)
    {
        if (HasJpegSignature(signature))
        {
            return DocumentFormat.Jpeg;
        }

        return HasPngSignature(signature)
            ? DocumentFormat.Png
            : DocumentFormat.Unknown;
    }

    private static bool HasJpegSignature(byte[] signature)
    {
        return signature.Length >= 3 &&
            signature[0] == 0xFF &&
            signature[1] == 0xD8 &&
            signature[2] == 0xFF;
    }

    private static bool HasPngSignature(byte[] signature)
    {
        ReadOnlySpan<byte> pngSignature =
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        return signature.AsSpan().StartsWith(pngSignature);
    }

    private static long GetPosition(Stream content)
    {
        if (!content.CanSeek)
        {
            return 0;
        }

        try
        {
            return content.Position;
        }
        catch (Exception exception)
            when (exception is IOException or NotSupportedException)
        {
            throw new DocumentValidationException(
                "The document content stream could not be read.",
                exception);
        }
    }

    private static void RestorePosition(Stream content, long position)
    {
        if (!content.CanSeek)
        {
            return;
        }

        try
        {
            content.Position = position;
        }
        catch (Exception exception)
            when (exception is IOException or NotSupportedException)
        {
            throw new DocumentValidationException(
                "The document content stream position could not be restored.",
                exception);
        }
    }

    private static async ValueTask DisposeReplayBufferAsync(
        MemoryStream? replayBuffer)
    {
        if (replayBuffer is not null)
        {
            await replayBuffer.DisposeAsync();
        }
    }

    private sealed record InspectionResult(
        byte[] Signature,
        long SizeBytes);

    private enum DocumentFormat
    {
        Unknown,
        Jpeg,
        Png
    }
}
