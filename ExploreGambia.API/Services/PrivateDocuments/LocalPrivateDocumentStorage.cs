using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Models.PrivateDocuments;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace ExploreGambia.API.Services.PrivateDocuments;

internal sealed class LocalPrivateDocumentStorage
    : IPrivateDocumentStorage, IPrivateDocumentStorageDeleteOutcome
{
    private const string ContentSuffix = ".content";
    private const string MetadataSuffix = ".metadata.json";
    private readonly IPrivateDocumentValidator validator;
    private readonly IPrivateDocumentStorageKeyGenerator keyGenerator;
    private readonly string rootPath;
    private readonly string rootPathWithSeparator;
    private readonly StringComparison pathComparison;

    public LocalPrivateDocumentStorage(
        IPrivateDocumentValidator validator,
        IPrivateDocumentStorageKeyGenerator keyGenerator,
        IOptions<PrivateDocumentStorageOptions> options,
        IWebHostEnvironment? environment = null)
    {
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(keyGenerator);
        ArgumentNullException.ThrowIfNull(options);

        var rootPath = options.Value.LocalStorageRoot;
        if (string.IsNullOrWhiteSpace(rootPath) ||
            !Path.IsPathFullyQualified(rootPath))
        {
            throw new DocumentConfigurationException();
        }

        this.validator = validator;
        this.keyGenerator = keyGenerator;
        this.rootPath = Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(rootPath));
        rootPathWithSeparator = this.rootPath +
            Path.DirectorySeparatorChar;
        pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!string.IsNullOrWhiteSpace(environment?.WebRootPath) &&
            PathsOverlap(
                this.rootPath,
                Path.GetFullPath(environment.WebRootPath)))
        {
            throw new DocumentConfigurationException();
        }
    }

    public async Task<StoredDocumentResult> UploadAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await using var validated = await validator.ValidateAsync(
            content,
            originalFileName,
            contentType,
            cancellationToken);

        var storageKey = keyGenerator.GenerateKey();
        var paths = ResolvePaths(storageKey);
        var temporaryToken = Guid.NewGuid().ToString("N");
        var temporaryContentPath =
            $"{paths.ContentPath}.{temporaryToken}.tmp";
        var temporaryMetadataPath =
            $"{paths.MetadataPath}.{temporaryToken}.tmp";
        var publishedContent = false;
        var publishedMetadata = false;
        var uploadCompleted = false;

        try
        {
            Directory.CreateDirectory(
                Path.GetDirectoryName(paths.ContentPath)!);

            await WriteContentAsync(
                validated.Content,
                temporaryContentPath,
                cancellationToken);
            await WriteMetadataAsync(
                new LocalDocumentMetadata(
                    1,
                    validated.ContentType,
                    validated.SizeBytes),
                temporaryMetadataPath,
                cancellationToken);

            PublishAtomically(
                temporaryMetadataPath,
                paths.MetadataPath);
            publishedMetadata = true;
            PublishAtomically(
                temporaryContentPath,
                paths.ContentPath);
            publishedContent = true;
            uploadCompleted = true;

            return new StoredDocumentResult(
                storageKey,
                validated.ContentType,
                validated.SizeBytes);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
            when (exception is IOException or UnauthorizedAccessException)
        {
            throw new DocumentStorageException(exception);
        }
        finally
        {
            CleanupUpload(
                temporaryContentPath,
                temporaryMetadataPath,
                !uploadCompleted && publishedContent
                    ? paths.ContentPath
                    : null,
                !uploadCompleted && publishedMetadata
                    ? paths.MetadataPath
                    : null);
        }
    }

    public async Task<StoredDocumentReadResult> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = ResolvePaths(storageKey);

        if (!File.Exists(paths.ContentPath) ||
            !File.Exists(paths.MetadataPath))
        {
            throw CreateNotFoundException();
        }

        FileStream? content = null;
        try
        {
            var metadata = await ReadMetadataAsync(
                paths.MetadataPath,
                cancellationToken);
            content = new FileStream(
                paths.ContentPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 81_920,
                FileOptions.Asynchronous |
                FileOptions.SequentialScan);

            if (content.Length != metadata.SizeBytes)
            {
                throw new IOException(
                    "Private document content size does not match metadata.");
            }

            return new StoredDocumentReadResult(
                content,
                metadata.ContentType,
                metadata.SizeBytes);
        }
        catch (FileNotFoundException)
        {
            content?.Dispose();
            throw CreateNotFoundException();
        }
        catch (DirectoryNotFoundException)
        {
            content?.Dispose();
            throw CreateNotFoundException();
        }
        catch (OperationCanceledException)
        {
            content?.Dispose();
            throw;
        }
        catch (Exception exception)
            when (exception is IOException or
                UnauthorizedAccessException or
                JsonException)
        {
            content?.Dispose();
            throw new DocumentStorageException(exception);
        }
    }

    public async Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default) =>
        _ = await DeleteWithOutcomeAsync(storageKey, cancellationToken);

    public Task<bool> DeleteWithOutcomeAsync(
        string storageKey,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var paths = ResolvePaths(storageKey);

        try
        {
            var wasMissing =
                !File.Exists(paths.ContentPath) &&
                !File.Exists(paths.MetadataPath);
            DeleteDocumentFiles(paths);
            return Task.FromResult(wasMissing);
        }
        catch (DirectoryNotFoundException)
        {
            return Task.FromResult(true);
        }
        catch (Exception exception)
            when (exception is IOException or UnauthorizedAccessException)
        {
            throw new DocumentStorageException(exception);
        }
    }

    private static void DeleteDocumentFiles(LocalDocumentPaths paths)
    {
        // Remove content first so a partially completed deletion can never be
        // opened as a valid document merely because metadata remains.
        File.Delete(paths.ContentPath);
        File.Delete(paths.MetadataPath);
    }

    private LocalDocumentPaths ResolvePaths(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) ||
            storageKey.Length > 512 ||
            Path.IsPathRooted(storageKey) ||
            storageKey.Contains('\\') ||
            storageKey.Split('/').Any(segment =>
                segment.Length == 0 ||
                segment.Length > 128 ||
                segment is "." or ".." ||
                segment.Any(character =>
                    !char.IsAsciiLetterOrDigit(character) &&
                    character is not '-' and not '_')))
        {
            throw new DocumentValidationException(
                "The private document storage key is invalid.");
        }

        var relativePath = storageKey.Replace(
            '/',
            Path.DirectorySeparatorChar);
        var basePath = EnsureBelowRoot(
            Path.GetFullPath(
                Path.Combine(rootPath, relativePath)));

        return new LocalDocumentPaths(
            EnsureBelowRoot(basePath + ContentSuffix),
            EnsureBelowRoot(basePath + MetadataSuffix));
    }

    private string EnsureBelowRoot(string candidatePath)
    {
        if (!candidatePath.StartsWith(
                rootPathWithSeparator,
                pathComparison))
        {
            throw new DocumentValidationException(
                "The private document storage key is invalid.");
        }

        return candidatePath;
    }

    private bool PathsOverlap(string firstPath, string secondPath)
    {
        var first = Path.TrimEndingDirectorySeparator(firstPath);
        var second = Path.TrimEndingDirectorySeparator(secondPath);
        var firstWithSeparator = first + Path.DirectorySeparatorChar;
        var secondWithSeparator = second + Path.DirectorySeparatorChar;

        return first.Equals(second, pathComparison) ||
            firstWithSeparator.StartsWith(
                secondWithSeparator,
                pathComparison) ||
            secondWithSeparator.StartsWith(
                firstWithSeparator,
                pathComparison);
    }

    private static async Task WriteContentAsync(
        Stream source,
        string path,
        CancellationToken cancellationToken)
    {
        await using var destination = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81_920,
            FileOptions.Asynchronous |
            FileOptions.SequentialScan |
            FileOptions.WriteThrough);
        await source.CopyToAsync(destination, cancellationToken);
        await destination.FlushAsync(cancellationToken);
    }

    private static void PublishAtomically(
        string temporaryPath,
        string destinationPath)
    {
        // Temporary and destination files share a directory, so the rename is
        // atomic on supported local filesystems and never overwrites a key.
        File.Move(
            temporaryPath,
            destinationPath,
            overwrite: false);
    }

    private static async Task WriteMetadataAsync(
        LocalDocumentMetadata metadata,
        string path,
        CancellationToken cancellationToken)
    {
        await using var destination = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4_096,
            FileOptions.Asynchronous |
            FileOptions.WriteThrough);
        await JsonSerializer.SerializeAsync(
            destination,
            metadata,
            cancellationToken: cancellationToken);
        await destination.FlushAsync(cancellationToken);
    }

    private static async Task<LocalDocumentMetadata> ReadMetadataAsync(
        string path,
        CancellationToken cancellationToken)
    {
        await using var source = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4_096,
            FileOptions.Asynchronous |
            FileOptions.SequentialScan);
        var metadata = await JsonSerializer.DeserializeAsync<
            LocalDocumentMetadata>(
            source,
            cancellationToken: cancellationToken);

        if (metadata is null ||
            metadata.Version != 1 ||
            (metadata.ContentType != "image/jpeg" &&
             metadata.ContentType != "image/png") ||
            metadata.SizeBytes <= 0)
        {
            throw new JsonException("Invalid private document metadata.");
        }

        return metadata;
    }

    private static void CleanupUpload(params string?[] paths)
    {
        foreach (var path in paths)
        {
            if (path is null)
            {
                continue;
            }

            try
            {
                File.Delete(path);
            }
            catch
            {
                // Preserve the primary failure. Orphan cleanup can be retried
                // operationally without exposing a partially published upload.
            }
        }
    }

    private static DocumentNotFoundException CreateNotFoundException() =>
        // Never include the opaque storage key or local path in the exception.
        new();

    private sealed record LocalDocumentPaths(
        string ContentPath,
        string MetadataPath);

    private sealed record LocalDocumentMetadata(
        int Version,
        string ContentType,
        long SizeBytes);
}
