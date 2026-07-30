using System.Net;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Services.Verification;
using ExploreGambia.API.Tests.Authorization;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

[Collection(IntegrationTestCollection.Name)]
public sealed class GuideVerificationMultipartIntegrationTests
{
    [Fact]
    public async Task Submit_BindsValidMultipartAndReturnsCreated()
    {
        SubmitGuideVerificationRequestDto? captured = null;
        var submittedAt = DateTime.UtcNow;
        var service = new Mock<IGuideVerificationSubmissionService>(
            MockBehavior.Strict);
        service.Setup(value => value.SubmitAsync(
                TestUsers.GuideId,
                It.IsAny<SubmitGuideVerificationRequestDto>(),
                It.IsAny<CancellationToken>()))
            .Callback<string, SubmitGuideVerificationRequestDto,
                CancellationToken>((_, request, _) => captured = request)
            .ReturnsAsync(new GuideVerificationSubmissionResponseDto(
                Guid.NewGuid(),
                "PendingReview",
                "NationalId",
                "GM",
                DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
                submittedAt));
        using var factory =
            GuideVerificationEndpointTestSupport.CreateFactory(service);
        using var client =
            factory.CreateAuthenticatedClient(TestUsers.GuideRole);

        var response = await client.PostAsync(
            GuideVerificationEndpointTestSupport.Endpoint,
            GuideVerificationEndpointTestSupport.Multipart());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(captured);
        Assert.Equal("NationalId", captured.DocumentType);
        Assert.Equal("GM", captured.IssuingCountry);
        Assert.Equal("1234", captured.DocumentNumberLastFour);
        Assert.Equal(3, captured.DocumentFront!.Length);
        Assert.Equal("image/jpeg", captured.DocumentFront.ContentType);
        Assert.Equal(4, captured.DocumentBack!.Length);
        Assert.Equal("image/png", captured.DocumentBack.ContentType);
    }
}
