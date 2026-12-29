using E_Recharge.Exceptions;
using E_Recharge.Models.DTOs;
using Microsoft.EntityFrameworkCore;

namespace E_Recharge.Helpers;

/// <summary>
/// Global exception handler. Converts any unhandled exception into the standard ApiResponse:
/// { "message": ..., "error": ..., "code": ..., "data": null }.
/// </summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException ex)                    // our custom business exceptions
        {
            await WriteErrorAsync(context, ApiResponse.Fail(ex.StatusCode, error: ex.Message));
        }
        catch (DbUpdateException ex)               // safety net for unique/FK constraints
        {
            logger.LogError(ex, "Database update conflict");
            await WriteErrorAsync(context, ApiResponse.Fail(
                StatusCodes.Status409Conflict, "Conflict.", "The request conflicts with an existing record."));
        }
        catch (Exception ex)                       // anything unexpected
        {
            logger.LogError(ex, "Unhandled exception");
            await WriteErrorAsync(context, ApiResponse.Fail(
                StatusCodes.Status500InternalServerError, "Server error.", "An unexpected error occurred."));
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, ApiResponse response)
    {
        if (context.Response.HasStarted) return;

        context.Response.Clear();
        context.Response.StatusCode = response.Code;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(response);
    }
}

public static class ExceptionHandlingMiddlewareExtensions
{
    /// <summary>Registers the custom exception middleware in the request pipeline.&lt;/summary&gt;
    public static IApplicationBuilder UseCustomExceptionHandling(this IApplicationBuilder app)
        => app.UseMiddleware<ExceptionHandlingMiddleware>();
}
