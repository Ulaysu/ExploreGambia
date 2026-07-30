using ExploreGambia.API.Controllers;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ExploreGambia.API.OpenApi;

/// <summary>
/// Adds the human-readable multipart contract for the Guide verification
/// submission endpoint. Storage implementation details are intentionally
/// excluded from the public API description.
/// </summary>
public sealed class GuideVerificationOperationFilter : IOperationFilter
{
    public void Apply(
        OpenApiOperation operation,
        OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType !=
            typeof(GuideVerificationController) ||
            context.MethodInfo.Name != nameof(
                GuideVerificationController.SubmitAsync))
        {
            return;
        }

        operation.Summary = "Submit identity evidence for Guide verification";
        operation.Description =
            """
            Submits identity evidence for the currently authenticated Guide.
            Supported document types are `NationalId`, `Passport`, and
            `DriversLicence`. `DocumentFront` is always required.
            `DocumentBack` is also required for `NationalId` and
            `DriversLicence`, but is not accepted for `Passport`.
            `IssuingCountry` must be an ISO 3166-1 alpha-2 country code,
            `DocumentExpiryDate` must be a future UTC date, and
            `DocumentNumberLastFour` may contain at most four ASCII
            letters or digits. JPEG and PNG files are accepted, subject to
            the configured private-document limit (5 MiB per file by
            default).

            Returns 409 when a submission is already pending or approved,
            retained evidence still requires cleanup, or another submission
            wins a concurrent request.
            """;
    }
}
