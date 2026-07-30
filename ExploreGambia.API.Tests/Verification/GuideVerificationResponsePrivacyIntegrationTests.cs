using System.Net;
using System.Text.Json;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Services.Verification;
using ExploreGambia.API.Tests.Authorization;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

[Collection(IntegrationTestCollection.Name)]
public sealed class GuideVerificationResponsePrivacyIntegrationTests
{
    [Fact]
    public async Task Submit_ResponseContainsOnlyPublicSubmissionFields()
    {
        var service = new Mock<IGuideVerificationSubmissionService>();
        service.Setup(value => value.SubmitAsync(
                It.IsAny<string>(),
                It.IsAny<SubmitGuideVerificationRequestDto>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuideVerificationSubmissionResponseDto(
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
                "PendingReview",
                "Passport",
                "GM",
                new DateOnly(2027, 1, 1),
                new DateTime(2026, 7, 30, 12, 0, 0, DateTimeKind.Utc)));
        using var factory =
            GuideVerificationEndpointTestSupport.CreateFactory(service);
        using var client =
            factory.CreateAuthenticatedClient(TestUsers.GuideRole);

        var response = await client.PostAsync(
            GuideVerificationEndpointTestSupport.Endpoint,
            GuideVerificationEndpointTestSupport.Multipart(
                documentType: "Passport",
                includeBack: false));
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var names = document.RootElement.EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name)
            .ToArray();
        Assert.Equal(
            new[]
            {
                "documentExpiryDate",
                "documentType",
                "issuingCountry",
                "status",
                "submittedAt",
                "verificationId"
            },
            names);
        Assert.DoesNotContain("key", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("url", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("1234", json, StringComparison.Ordinal);
    }
}
