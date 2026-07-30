using ExploreGambia.API.Data;
using ExploreGambia.API.Services.Verification;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExploreGambia.API.Tests.Verification;

public sealed class OrphanedPrivateDocumentStoreTests
{
    [Fact]
    public async Task EnqueueAsync_DurablyRecordsOpaqueKeyForRetry()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ExploreGambiaDbContext>()
            .UseSqlite(connection)
            .Options;
        await using (var setup = new ExploreGambiaDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
        }

        var services = new ServiceCollection();
        services.AddScoped(_ => new ExploreGambiaDbContext(options));
        await using var serviceProvider = services.BuildServiceProvider();
        var store = new OrphanedPrivateDocumentStore(
            serviceProvider.GetRequiredService<IServiceScopeFactory>(),
            new FixedTimeProvider(
                new DateTimeOffset(
                    2026,
                    7,
                    30,
                    12,
                    0,
                    0,
                    TimeSpan.Zero)));

        await store.EnqueueAsync("opaque/key", nameof(IOException));
        await store.EnqueueAsync("opaque/key", nameof(TimeoutException));

        await using var verification = new ExploreGambiaDbContext(options);
        var queued = await verification.OrphanedPrivateDocuments.SingleAsync();
        Assert.Equal("opaque/key", queued.StorageKey);
        Assert.Equal(2, queued.CleanupAttempts);
        Assert.Equal(nameof(TimeoutException), queued.LastCleanupErrorType);
        Assert.Equal(
            new DateTime(2026, 7, 30, 12, 0, 0, DateTimeKind.Utc),
            queued.LastCleanupAttemptAt);
    }

    private sealed class FixedTimeProvider(DateTimeOffset value)
        : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
