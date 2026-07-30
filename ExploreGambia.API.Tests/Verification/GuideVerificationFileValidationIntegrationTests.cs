using System.Net;
using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Services.Verification;
using ExploreGambia.API.Tests.Authorization;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

[Collection(IntegrationTestCollection.Name)]
public sealed class GuideVerificationFileValidationIntegrationTests
{
    [Theory]
    [InlineData("The document content is not a supported image.")]
    [InlineData("The document exceeds the maximum allowed size.")]
    public async Task Submit_MapsDocumentValidationFailureToSafeHttp400(
        string safeMessage)
    {
        var service = new Mock<IGuideVerificationSubmissionService>();
        service.Setup(value => value.SubmitAsync(
                It.IsAny<string>(),
                It.IsAny<SubmitGuideVerificationRequestDto>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DocumentValidationException(safeMessage));
        using var factory =
            GuideVerificationEndpointTestSupport.CreateFactory(service);
        using var client =
            factory.CreateAuthenticatedClient(TestUsers.GuideRole);

        var response = await client.PostAsync(
            GuideVerificationEndpointTestSupport.Endpoint,
            GuideVerificationEndpointTestSupport.Multipart(
                front: [0x00]));
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(DocumentValidationException.SafeMessage, body);
        Assert.DoesNotContain(safeMessage, body);
        Assert.DoesNotContain("provider", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("storage", body, StringComparison.OrdinalIgnoreCase);
    }
}
