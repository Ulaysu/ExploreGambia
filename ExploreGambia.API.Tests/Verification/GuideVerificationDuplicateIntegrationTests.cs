using System.Net;
using ExploreGambia.API.Exceptions.Verification;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Services.Verification;
using ExploreGambia.API.Tests.Authorization;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

[Collection(IntegrationTestCollection.Name)]
public sealed class GuideVerificationDuplicateIntegrationTests
{
    [Theory]
    [InlineData(VerificationSubmissionConflictReason.AlreadyPending)]
    [InlineData(VerificationSubmissionConflictReason.AlreadyApproved)]
    [InlineData(VerificationSubmissionConflictReason.EvidenceCleanupPending)]
    [InlineData(VerificationSubmissionConflictReason.ConcurrentSubmission)]
    public async Task Submit_MapsWorkflowConflictToSafeHttp409(
        VerificationSubmissionConflictReason reason)
    {
        var service = new Mock<IGuideVerificationSubmissionService>();
        service.Setup(value => value.SubmitAsync(
                It.IsAny<string>(),
                It.IsAny<SubmitGuideVerificationRequestDto>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new VerificationSubmissionConflictException(reason));
        using var factory =
            GuideVerificationEndpointTestSupport.CreateFactory(service);
        using var client =
            factory.CreateAuthenticatedClient(TestUsers.GuideRole);

        var response = await client.PostAsync(
            GuideVerificationEndpointTestSupport.Endpoint,
            GuideVerificationEndpointTestSupport.Multipart());
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(
            new VerificationSubmissionConflictException(reason).Message,
            body);
        Assert.DoesNotContain("storage", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("database", body, StringComparison.OrdinalIgnoreCase);
    }
}
