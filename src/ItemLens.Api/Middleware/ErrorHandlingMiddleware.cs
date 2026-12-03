using ItemLens.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace ItemLens.Api.Middleware;

/// <summary>Maps business exceptions to RFC 7807 problem responses so controllers stay thin.</summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException ex)
        {
            int status = ex switch
            {
                NotFoundException => StatusCodes.Status404NotFound,
                ConflictException => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest,
            };
            await WriteProblem(context, status, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled error on {Path}", context.Request.Path);
            await WriteProblem(context, StatusCodes.Status500InternalServerError, "An unexpected error occurred.");
        }
    }

    private static Task WriteProblem(HttpContext context, int status, string detail)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Detail = detail, Title = ReasonFor(status) },
            options: null, contentType: "application/problem+json");
    }

    private static string ReasonFor(int status) => status switch
    {
        404 => "Not Found",
        409 => "Conflict",
        400 => "Bad Request",
        _ => "Server Error",
    };
}
