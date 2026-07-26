using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Services.PrivateDocuments.Validation;
using Microsoft.Extensions.Options;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentValidatorTests
{
    private static readonly byte[] JpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];

    private static readonly byte[] PngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x01];

    public static TheoryData<byte[]> UnsupportedDocuments =>
        new()
        {
            System.Text.Encoding.UTF8.GetBytes("<svg></svg>"),
            new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 },
            System.Text.Encoding.ASCII.GetBytes("%PDF-1.7"),
            new byte[] { 0x4D, 0x5A, 0x90, 0x00 },
            new byte[] { 0x50, 0x4B, 0x03, 0x04 },
            System.Text.Encoding.UTF8.GetBytes("<html></html>"),
            System.Text.Encoding.UTF8.GetBytes("#!/bin/sh"),
            System.Text.Encoding.UTF8.GetBytes("RIFF1234WEBP")
        };

    [Theory]
    [InlineData("passport.jpg", "image/jpeg")]
    [InlineData("passport.jpeg", "image/jpeg")]
    [InlineData("passport.JPEG", "IMAGE/JPEG")]
    public async Task ValidateAsync_WithValidJpeg_Succeeds(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(JpegBytes);
        var validator = CreateValidator();

        await using var result = await validator.ValidateAsync(
            content,
            fileName,
            contentType);

        Assert.Same(content, result.Content);
        Assert.Equal("image/jpeg", result.ContentType);
        Assert.Equal(JpegBytes.Length, result.SizeBytes);
    }

    [Theory]
    [InlineData("passport.png", "image/jpeg")]
    [InlineData("passport.jpg", "image/png")]
    [InlineData("passport.png", "image/png")]
    public async Task ValidateAsync_WithJpegMetadataMismatch_Throws(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(JpegBytes);
        var validator = CreateValidator();

        await Assert.ThrowsAsync<DocumentValidationException>(
            async () => await validator.ValidateAsync(
                content,
                fileName,
                contentType));
    }

    [Theory]
    [InlineData("passport.png", "image/png")]
    [InlineData("passport.PNG", "IMAGE/PNG")]
    public async Task ValidateAsync_WithValidPng_Succeeds(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(PngBytes);
        var validator = CreateValidator();

        await using var result = await validator.ValidateAsync(
            content,
            fileName,
            contentType);

        Assert.Equal("image/png", result.ContentType);
        Assert.Equal(PngBytes.Length, result.SizeBytes);
    }

    [Theory]
    [InlineData("passport.jpg", "image/png")]
    [InlineData("passport.png", "image/jpeg")]
    [InlineData("passport.jpg", "image/jpeg")]
    public async Task ValidateAsync_WithPngMetadataMismatch_Throws(
        string fileName,
        string contentType)
    {
        await using var content = new MemoryStream(PngBytes);
        var validator = CreateValidator();

        await Assert.ThrowsAsync<DocumentValidationException>(
            async () => await validator.ValidateAsync(
                content,
                fileName,
                contentType));
    }

    [Theory]
    [MemberData(nameof(UnsupportedDocuments))]
    public async Task ValidateAsync_WithUnsupportedFormat_Throws(
        byte[] bytes)
    {
        await using var content = new MemoryStream(bytes);
        var validator = CreateValidator();

        await Assert.ThrowsAsync<DocumentValidationException>(
            async () => await validator.ValidateAsync(
                content,
                "document.jpg",
                "image/jpeg"));
    }

    [Fact]
    public async Task ValidateAsync_WithNonZeroPosition_RestoresPosition()
    {
        var prefixedBytes = new byte[] { 1, 2, 3 }.Concat(JpegBytes).ToArray();
        await using var content = new MemoryStream(prefixedBytes)
        {
            Position = 3
        };
        var validator = CreateValidator();

        await using var result = await validator.ValidateAsync(
            content,
            "passport.jpg",
            "image/jpeg");

        Assert.Same(content, result.Content);
        Assert.Equal(3, content.Position);
        Assert.Equal(JpegBytes.Length, result.SizeBytes);
    }

    [Fact]
    public async Task ValidateAsync_WithNonSeekableStream_ReplaysAllBytes()
    {
        await using var content = new NonSeekableReadStream(JpegBytes);
        var validator = CreateValidator();

        await using var result = await validator.ValidateAsync(
            content,
            "passport.jpg",
            "image/jpeg");
        using var copy = new MemoryStream();
        await result.Content.CopyToAsync(copy);

        Assert.Equal(JpegBytes, copy.ToArray());
        Assert.NotSame(content, result.Content);
    }

    [Fact]
    public async Task ValidateAsync_WithExactlyMaximumSize_Succeeds()
    {
        var bytes = JpegBytes.Concat(new byte[6]).ToArray();
        await using var content = new MemoryStream(bytes);
        var validator = CreateValidator(bytes.Length);

        await using var result = await validator.ValidateAsync(
            content,
            "passport.jpg",
            "image/jpeg");

        Assert.Equal(bytes.Length, result.SizeBytes);
    }

    [Fact]
    public async Task ValidateAsync_WithOneByteOverMaximum_Throws()
    {
        await using var content = new MemoryStream(JpegBytes);
        var validator = CreateValidator(JpegBytes.Length - 1);

        await Assert.ThrowsAsync<DocumentValidationException>(
            async () => await validator.ValidateAsync(
                content,
                "passport.jpg",
                "image/jpeg"));
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyStream_Throws()
    {
        await using var content = new MemoryStream();
        var validator = CreateValidator();

        await Assert.ThrowsAsync<DocumentValidationException>(
            async () => await validator.ValidateAsync(
                content,
                "passport.jpg",
                "image/jpeg"));
    }

    [Fact]
    public async Task ValidateAsync_IgnoresMisleadingReportedLength()
    {
        await using var content = new MisleadingLengthStream(
            JpegBytes,
            reportedLength: long.MaxValue);
        var validator = CreateValidator(JpegBytes.Length);

        await using var result = await validator.ValidateAsync(
            content,
            "passport.jpg",
            "image/jpeg");

        Assert.Equal(JpegBytes.Length, result.SizeBytes);
    }

    [Fact]
    public async Task ValidateAsync_WithPreCancelledToken_ThrowsCancellation()
    {
        await using var content = new MemoryStream(JpegBytes);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var validator = CreateValidator();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await validator.ValidateAsync(
                content,
                "passport.jpg",
                "image/jpeg",
                cancellation.Token));
    }

    [Fact]
    public async Task ValidateAsync_WhenBufferingIsCancelled_StopsReading()
    {
        await using var content = new BlockingReadStream();
        using var cancellation = new CancellationTokenSource(
            TimeSpan.FromMilliseconds(100));
        var validator = CreateValidator();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await validator.ValidateAsync(
                content,
                "passport.jpg",
                "image/jpeg",
                cancellation.Token));
    }

    private static PrivateDocumentValidator CreateValidator(
        long maximumSizeBytes = 5 * 1024 * 1024)
    {
        var options = Options.Create(
            new PrivateDocumentStorageOptions
            {
                MaxFileSizeBytes = maximumSizeBytes,
                AllowedContentTypes = ["image/jpeg", "image/png"],
                AllowedExtensions = [".jpg", ".jpeg", ".png"]
            });
        var fileNameValidator =
            new PrivateDocumentFileNameValidator(options);

        return new PrivateDocumentValidator(
            fileNameValidator,
            options);
    }

    private sealed class NonSeekableReadStream(byte[] bytes) : Stream
    {
        private readonly MemoryStream inner = new(bytes);

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();
        public override void SetLength(long value) =>
            throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class MisleadingLengthStream(
        byte[] bytes,
        long reportedLength) : MemoryStream(bytes)
    {
        public override long Length => reportedLength;
    }

    private sealed class BlockingReadStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();
        public override void SetLength(long value) =>
            throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
