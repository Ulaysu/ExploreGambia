using ExploreGambia.API.Services.Verification;
using ExploreGambia.API.Tests.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace ExploreGambia.API.Tests.Verification;

internal static class GuideVerificationEndpointTestSupport
{
    public const string Endpoint = "/api/v1/guides/me/verification";

    public static AuthorizationTestWebApplicationFactory CreateFactory(
        Mock<IGuideVerificationSubmissionService> service) =>
        new(services =>
        {
            services.RemoveAll<IGuideVerificationSubmissionService>();
            services.AddSingleton(service.Object);
        });

    public static MultipartFormDataContent Multipart(
        string documentType = "NationalId",
        bool includeBack = true,
        byte[]? front = null)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(documentType), "DocumentType");
        content.Add(new StringContent("GM"), "IssuingCountry");
        content.Add(new StringContent("1234"), "DocumentNumberLastFour");
        content.Add(
            new StringContent(
                DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1))
                    .ToString("yyyy-MM-dd")),
            "DocumentExpiryDate");
        var frontContent = new ByteArrayContent(
            front ?? [0xFF, 0xD8, 0xFF]);
        frontContent.Headers.ContentType =
            new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        content.Add(frontContent, "DocumentFront", "front.jpg");
        if (includeBack)
        {
            var backContent = new ByteArrayContent([0x89, 0x50, 0x4E, 0x47]);
            backContent.Headers.ContentType =
                new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
            content.Add(backContent, "DocumentBack", "back.png");
        }

        return content;
    }
}
