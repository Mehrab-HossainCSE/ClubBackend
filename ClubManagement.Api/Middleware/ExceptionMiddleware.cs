using System.Text.Json;
using ClubManagement.Models.Responses;

namespace ClubManagement.Api.Middleware;

/// <summary>Logs unhandled errors and returns a generic message without internal details.</summary>
public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error on {Method} {Path}", context.Request.Method, context.Request.Path);

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            var body = Result.Fail("The server could not complete the request. Please try again.");
            await context.Response.WriteAsync(JsonSerializer.Serialize(body));
        }
    }
}
