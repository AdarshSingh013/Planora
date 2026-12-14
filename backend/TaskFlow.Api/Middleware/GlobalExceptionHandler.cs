using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace TaskFlow.Api.Middleware;

/// <summary>
/// Centralized exception handler returning RFC 7807 Problem Details without exposing stack traces.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        if (exception is AppException appException)
        {
            logger.LogWarning(
                "Request failed with {StatusCode} ({Title}) for {Method} {Path} with TraceId {TraceId}",
                appException.StatusCode,
                appException.Title,
                httpContext.Request.Method,
                httpContext.Request.Path,
                traceId);

            httpContext.Response.StatusCode = appException.StatusCode;

            ProblemDetails problemDetails = appException.Errors is not null
                ? new HttpValidationProblemDetails(appException.Errors)
                {
                    Status = appException.StatusCode,
                    Title = appException.Title,
                    Detail = appException.Message
                }
                : new ProblemDetails
                {
                    Status = appException.StatusCode,
                    Title = appException.Title,
                    Detail = appException.Message
                };

            problemDetails.Extensions["traceId"] = traceId;

            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = problemDetails
            });
        }

        logger.LogError(
            exception,
            "Unhandled exception for {Method} {Path} with TraceId {TraceId}",
            httpContext.Request.Method,
            httpContext.Request.Path,
            traceId);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        var serverError = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Detail = "An unexpected error occurred while processing your request."
        };
        serverError.Extensions["traceId"] = traceId;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = serverError
        });
    }
}
