using ExploreGambia.API.Models.Configurations;
using ExploreGambia.API.Services.PrivateDocuments;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;

namespace ExploreGambia.API.Tests.PrivateDocuments;

public sealed class PrivateDocumentStorageKeyGeneratorTests
{
    [Fact]
    public void GenerateKey_UsesPrefixUtcPartitionAndSafeRandomId()
    {
        var generator = CreateGenerator("provider-verification");

        var key = generator.GenerateKey();

        Assert.Matches(
            new Regex(
                "^provider-verification/2026/07/[a-f0-9]{32}$",
                RegexOptions.CultureInvariant),
            key);
    }

    [Fact]
    public void GenerateKey_RepeatedlyProducesUniqueKeys()
    {
        var generator = CreateGenerator("private");

        var keys = Enumerable.Range(0, 10_000)
            .Select(_ => generator.GenerateKey())
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(10_000, keys.Count);
    }

    [Theory]
    [InlineData("alice@example.com")]
    [InlineData("passport-alice.jpg")]
    [InlineData("USR-123456")]
    [InlineData("DOC-987654")]
    public void GenerateKey_DoesNotContainClientData(string clientData)
    {
        var generator = CreateGenerator("provider-verification");

        var key = generator.GenerateKey();

        Assert.DoesNotContain(
            clientData,
            key,
            StringComparison.OrdinalIgnoreCase);
    }

    private static PrivateDocumentStorageKeyGenerator CreateGenerator(
        string prefix)
    {
        var options = Options.Create(
            new PrivateDocumentStorageOptions
            {
                StoragePrefix = prefix
            });
        var clock = new FixedTimeProvider(
            new DateTimeOffset(
                2026,
                7,
                26,
                12,
                0,
                0,
                TimeSpan.Zero));

        return new PrivateDocumentStorageKeyGenerator(options, clock);
    }

    private sealed class FixedTimeProvider(DateTimeOffset value)
        : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
