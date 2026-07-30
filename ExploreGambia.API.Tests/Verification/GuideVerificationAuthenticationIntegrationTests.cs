using System.Net;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Services.Verification;
using ExploreGambia.API.Tests.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

[Collection(IntegrationTestCollection.Name)]
public sealed class GuideVerificationAuthenticationIntegrationTests
{
    private const string Endpoint = "/api/v1/guides/me/verification";

    [Fact]
    public async Task Submit_RejectsAnonymousRequestBeforeService()
    {
        var service = CreateService();
        using var factory = CreateFactory(service);
        using var client = factory.CreateClient();

        var response = await client.PostAsync(Endpoint, Multipart());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        service.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(TestUsers.UserRole)]
    [InlineData(TestUsers.AdminRole)]
    public async Task Submit_RejectsNonGuideRoleBeforeService(string role)
    {
        var service = CreateService();
        using var factory = CreateFactory(service);
        using var client = factory.CreateAuthenticatedClient(role);

        var response = await client.PostAsync(Endpoint, Multipart());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        service.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Submit_AllowsGuideAndUsesAuthenticatedUserId()
    {
        var service = CreateService();
        service.Setup(value => value.SubmitAsync(
                TestUsers.GuideId,
                It.IsAny<SubmitGuideVerificationRequestDto>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GuideVerificationSubmissionResponseDto(
                Guid.NewGuid(),
                "PendingReview",
                "Passport",
                "GM",
                DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1)),
                DateTime.UtcNow));
        using var factory = CreateFactory(service);
        using var client =
            factory.CreateAuthenticatedClient(TestUsers.GuideRole);

        var response = await client.PostAsync(Endpoint, Multipart());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        service.VerifyAll();
    }

    private static Mock<IGuideVerificationSubmissionService> CreateService() =>
        new(MockBehavior.Strict);

    private static AuthorizationTestWebApplicationFactory CreateFactory(
        Mock<IGuideVerificationSubmissionService> service) =>
        new(services =>
        {
            services.RemoveAll<IGuideVerificationSubmissionService>();
            services.AddSingleton(service.Object);
        });

    private static MultipartFormDataContent Multipart()
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent("Passport"), "DocumentType");
        content.Add(new StringContent("GM"), "IssuingCountry");
        content.Add(
            new StringContent(
                DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1))
                    .ToString("yyyy-MM-dd")),
            "DocumentExpiryDate");
        content.Add(
            new ByteArrayContent([0xFF, 0xD8, 0xFF]),
            "DocumentFront",
            "front.jpg");
        return content;
    }
}
