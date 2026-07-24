using Casework.Api.Auth;
using Casework.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Casework.Api.Middleware;

/// <summary>
/// One place that turns any unhandled exception into an RFC 9457 <c>ProblemDetails</c>
/// response. Domain rule violations become meaningful 4xx codes; anything unexpected is a
/// 500 with no internal details leaked. Implemented with the .NET 8+ <see cref="IExceptionHandler"/>.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = Map(exception);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception");
        }

        httpContext.Response.StatusCode = status;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = status >= StatusCodes.Status500InternalServerError ? "An unexpected error occurred." : exception.Message,
                Extensions =
                {
                    [CorrelationIdMiddleware.HeaderName.ToLowerInvariant()] =
                        httpContext.Items[CorrelationIdMiddleware.HeaderName] as string
                }
            }
        });
    }

    private static (int Status, string Title) Map(Exception exception) => exception switch
    {
        IllegalCaseTransitionException => (StatusCodes.Status422UnprocessableEntity, "Illegal case transition"),
        DomainValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
        DomainException => (StatusCodes.Status400BadRequest, "Domain rule violated"),
        Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Concurrent update conflict"),
        KeyNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
        UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Forbidden"),
        _ => (StatusCodes.Status500InternalServerError, "Server error")
    };
}
