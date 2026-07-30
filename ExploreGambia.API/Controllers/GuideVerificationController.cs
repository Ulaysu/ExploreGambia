using System.Security.Claims;
using Asp.Versioning;
using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Models.DTOs;
using ExploreGambia.API.Services.Verification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExploreGambia.API.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/guides/me/verification")]
[ApiController]
public sealed class GuideVerificationController(
    IGuideVerificationSubmissionService submissionService)
    : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "Guide")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(
        typeof(GuideVerificationSubmissionResponseDto),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<GuideVerificationSubmissionResponseDto>>
        SubmitAsync(
            [FromForm] SubmitGuideVerificationRequestDto request,
            CancellationToken cancellationToken)
    {
        var authenticatedUserId =
            User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(authenticatedUserId))
        {
            throw new AuthenticationFailedException(
                "The authenticated user identifier is unavailable.");
        }

        var response = await submissionService.SubmitAsync(
            authenticatedUserId,
            request,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, response);
    }
}
