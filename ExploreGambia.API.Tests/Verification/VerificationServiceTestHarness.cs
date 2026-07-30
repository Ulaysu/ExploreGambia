using ExploreGambia.API.Data;
using ExploreGambia.API.Models.Domain;
using ExploreGambia.API.Models.Verification;
using ExploreGambia.API.Services.PrivateDocuments;
using ExploreGambia.API.Services.Verification;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

internal sealed class VerificationServiceTestHarness : IAsyncDisposable
{
    private readonly SqliteConnection connection;

    private VerificationServiceTestHarness(
        SqliteConnection connection,
        ExploreGambiaDbContext dbContext,
        TourGuide guide,
        DateTimeOffset now)
    {
        this.connection = connection;
        DbContext = dbContext;
        Guide = guide;
        Now = now;
    }

    public ExploreGambiaDbContext DbContext { get; }
    public TourGuide Guide { get; }
    public DateTimeOffset Now { get; }
    public Mock<IGuideVerificationEvidenceUploader> Uploader { get; } = new();
    public Mock<IPrivateDocumentStorage> Storage { get; } = new();
    public Mock<IOrphanedPrivateDocumentStore> OrphanStore { get; } = new();

    public static async Task<VerificationServiceTestHarness> CreateAsync(
        ProviderVerification? verification = null,
        SaveChangesInterceptor? saveChangesInterceptor = null)
    {
        var connection = new SqliteConnection(
            "Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();
        var optionsBuilder =
            new DbContextOptionsBuilder<ExploreGambiaDbContext>()
                .UseSqlite(connection);
        if (saveChangesInterceptor is not null)
        {
            optionsBuilder.AddInterceptors(saveChangesInterceptor);
        }

        var options = optionsBuilder.Options;
        var dbContext = new ExploreGambiaDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var guide = new TourGuide
        {
            TourGuideId = Guid.NewGuid(),
            UserId = "guide-user",
            FullName = "Test Guide",
            Email = "guide@example.test"
        };
        if (verification is not null)
        {
            verification.TourGuideId = guide.TourGuideId;
            verification.TourGuide = guide;
            guide.Verification = verification;
        }

        dbContext.Add(guide);
        await dbContext.SaveChangesAsync();
        return new VerificationServiceTestHarness(
            connection,
            dbContext,
            guide,
            new DateTimeOffset(2026, 7, 30, 12, 0, 0, TimeSpan.Zero));
    }

    public GuideVerificationSubmissionService CreateService()
    {
        var clock = new FixedTimeProvider(Now);
        return new GuideVerificationSubmissionService(
            DbContext,
            new AuthenticatedGuideResolver(DbContext),
            new GuideVerificationEligibilityPolicy(),
            new GuideVerificationSubmissionValidator(clock),
            Uploader.Object,
            new GuideVerificationRecordFactory(),
            new GuideVerificationSubmissionResponseMapper(),
            Storage.Object,
            OrphanStore.Object,
            clock,
            NullLogger<GuideVerificationSubmissionService>.Instance);
    }

    public void ArrangeEvidence(string frontKey, string? backKey = null) =>
        Uploader.Setup(value => value.UploadAsync(
                It.IsAny<IdentityDocumentType>(),
                It.IsAny<IFormFile?>(),
                It.IsAny<IFormFile?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UploadedGuideVerificationEvidence(
                frontKey,
                backKey));

    public async ValueTask DisposeAsync()
    {
        await DbContext.DisposeAsync();
        await connection.DisposeAsync();
    }

    private sealed class FixedTimeProvider(DateTimeOffset value)
        : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
