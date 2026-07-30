using System.Net;
using ExploreGambia.API.Exceptions;
using ExploreGambia.API.Exceptions.Verification;

namespace ExploreGambia.API.Middleware
{
    public class GlobalExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> logger;
        private readonly RequestDelegate next;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger,
            RequestDelegate next)
        {
            this.logger = logger;
            this.next = next;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            try
            {
                await next(httpContext);
            }
            catch (Exception ex)
            {
                var errorId = Guid.NewGuid();

                if (ex is VerificationSubmissionValidationException
                    or VerificationSubmissionConflictException
                    or GuideProfileNotFoundException)
                {
                    logger.LogWarning(
                        "Guide verification request rejected. ErrorId: {ErrorId}. ExceptionType: {ExceptionType}",
                        errorId,
                        ex.GetType().Name);
                }
                else if (ex is DocumentValidationException
                    or DocumentNotFoundException)
                {
                    logger.LogWarning(
                        "Private document request rejected. ErrorId: {ErrorId}. ExceptionType: {ExceptionType}",
                        errorId,
                        ex.GetType().Name);
                }
                else if (ex is DocumentStorageException
                    or DocumentConfigurationException)
                {
                    logger.LogError(
                        "Private document operation failed. ErrorId: {ErrorId}. ExceptionType: {ExceptionType}. InnerExceptionType: {InnerExceptionType}",
                        errorId,
                        ex.GetType().Name,
                        ex.InnerException?.GetType().Name);
                }
                else
                {
                    logger.LogError(
                        ex,
                        "Unhandled exception occurred. ErrorId: {ErrorId}",
                        errorId);
                }

                var statusCode = HttpStatusCode.InternalServerError;
                var errorCode = "internal_server_error";
                var errorMessage = "Something went wrong. We are looking into resolving this.";
                object errorDetails = Array.Empty<string>();

                if (ex is VerificationSubmissionValidationException
                    verificationValidationException)
                {
                    statusCode = HttpStatusCode.BadRequest;
                    errorCode = "verification_submission_invalid";
                    errorMessage = verificationValidationException.Message;
                    errorDetails = verificationValidationException.Errors;
                }
                else if (ex is GuideProfileNotFoundException)
                {
                    statusCode = HttpStatusCode.NotFound;
                    errorCode = "guide_profile_not_found";
                    errorMessage = GuideProfileNotFoundException.SafeMessage;
                }
                else if (ex is VerificationSubmissionConflictException
                    verificationConflictException)
                {
                    statusCode = HttpStatusCode.Conflict;
                    errorCode = "verification_submission_conflict";
                    errorMessage = verificationConflictException.Message;
                }
                else if (ex is DocumentValidationException)
                {
                    statusCode = HttpStatusCode.BadRequest;
                    errorCode = "document_validation_failed";
                    errorMessage = DocumentValidationException.SafeMessage;
                }
                else if (ex is DocumentNotFoundException)
                {
                    statusCode = HttpStatusCode.NotFound;
                    errorCode = "document_not_found";
                    errorMessage = DocumentNotFoundException.SafeMessage;
                }
                else if (ex is DocumentStorageException)
                {
                    statusCode = HttpStatusCode.ServiceUnavailable;
                    errorCode = "document_storage_unavailable";
                    errorMessage = DocumentStorageException.SafeMessage;
                }
                else if (ex is DocumentConfigurationException)
                {
                    statusCode = HttpStatusCode.InternalServerError;
                    errorCode = "document_storage_configuration_error";
                    errorMessage = "Private document storage is unavailable.";
                }
                else if (ex is BookingNotFoundException
                    || ex is TourNotFoundException
                    || ex is TourGuideNotFoundException
                    || ex is PaymentNotFoundException
                    || ex is ReviewNotFoundException)
                {
                    statusCode = HttpStatusCode.NotFound;
                    errorCode = "resource_not_found";
                    errorMessage = ex.Message;
                }
                else if (ex is BusinessRuleException)
                {
                    statusCode = HttpStatusCode.Conflict;
                    errorCode = "business_rule_violation";
                    errorMessage = ex.Message;
                }
                // Authentication failures use 401 so clients can re-authenticate instead of treating them as authorization denials.
                else if (ex is AuthenticationFailedException)
                {
                    statusCode = HttpStatusCode.Unauthorized;
                    errorCode = "unauthorized";
                    errorMessage = ex.Message;
                }
                else if (ex is UnauthorizedAccessException)
                {
                    statusCode = HttpStatusCode.Forbidden;
                    errorCode = "forbidden";
                    errorMessage = ex.Message;
                }

                httpContext.Response.StatusCode = (int)statusCode;
                httpContext.Response.ContentType = "application/json";

                var error = new
                {
                    ErrorId = errorId,
                    Code = errorCode,
                    Message = errorMessage,
                    Details = errorDetails
                };

                await httpContext.Response.WriteAsJsonAsync(error);
            }
        }
    }
}
