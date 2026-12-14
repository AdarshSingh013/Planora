using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TaskFlow.Api.Middleware;

namespace TaskFlow.Tests;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task TryHandleAsync_ReturnsSafeProblemDetails_WithoutExposingExceptionDetails()
    {
        ProblemDetailsContext? capturedContext = null;
        var problemDetailsService = new Mock<IProblemDetailsService>();
        problemDetailsService
            .Setup(s => s.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(ctx => capturedContext = ctx)
            .ReturnsAsync(true);

        var handler = new GlobalExceptionHandler(
            problemDetailsService.Object,
            NullLogger<GlobalExceptionHandler>.Instance);

        var httpContext = new DefaultHttpContext
        {
            TraceIdentifier = "trace-123"
        };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = "/api/test";

        var handled = await handler.TryHandleAsync(
            httpContext,
            new InvalidOperationException("Sensitive internal database detail"),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
        Assert.NotNull(capturedContext);
        Assert.Equal(StatusCodes.Status500InternalServerError, capturedContext.ProblemDetails.Status);
        Assert.DoesNotContain("Sensitive internal database detail", capturedContext.ProblemDetails.Title);
        Assert.DoesNotContain("Sensitive internal database detail", capturedContext.ProblemDetails.Detail);
        Assert.True(capturedContext.ProblemDetails.Extensions.ContainsKey("traceId"));
    }
}
