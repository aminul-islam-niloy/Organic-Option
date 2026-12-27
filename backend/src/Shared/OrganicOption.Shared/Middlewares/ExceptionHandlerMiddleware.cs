using System.Data.Common;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrganicOption.Shared.Exceptions;
using OrganicOption.Shared.Localization;
using OrganicOption.Shared.Models;

namespace OrganicOption.Shared.Middlewares;

/// <summary>
/// Converts exceptions into a <see cref="ResponseMessage{T}"/> body. Unlike the reference service, domain errors
/// use their real HTTP status code (ADR-06); the body shape is the same.
/// </summary>
public sealed class ExceptionHandlerMiddleware
{
    // Readable UTF-8 (Bangla text is not escaped) and snake_case enums, same as the API JSON.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlerMiddleware> _logger;
    private readonly IWebHostEnvironment _environment;

    public ExceptionHandlerMiddleware(RequestDelegate next, ILogger<ExceptionHandlerMiddleware> logger, IWebHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    /// <summary>
    /// BE-174: the browser went away. While it was still sending, reading its data fails with an <see cref="IOException"/> (a reset
    /// stream) or a <see cref="BadHttpRequestException"/> (unexpected end), sometimes a moment before RequestAborted is set.
    /// </summary>
    internal static bool BrokenOff(Exception exception, HttpContext context) => exception switch
    {
        OperationCanceledException => context.RequestAborted.IsCancellationRequested,
        Microsoft.AspNetCore.Connections.ConnectionResetException or Microsoft.AspNetCore.Connections.ConnectionAbortedException => true,
        IOException io => context.RequestAborted.IsCancellationRequested || io.Message.Contains("client reset the request stream", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var locale = RequestLocale.From(context) ?? "en";
        var localizer = context.RequestServices.GetService<IErrorMessageLocalizer>();
        string L(string text) => localizer?.Localize(text, locale) ?? text;

        var (status, message) = exception switch
        {
            ValidationException v => (422, JsonSerializer.Serialize(
                v.Failures.ToDictionary(f => f.Key, f => f.Value.Select(L).ToArray()), JsonOptions)),
            BadRequestException => (400, exception.Message),
            NotFoundException => (404, exception.Message),
            ConflictException => (409, exception.Message),
            DbUpdateConcurrencyException => (409, "The record was changed by someone else. Please reload and try again."),
            // The same thing twice (a double click, two calls at once): the database kept the first one.
            DbUpdateException { InnerException: DbException { SqlState: "23505" } } => (409, "This was saved already. Please reload and look at it."),
            ForbiddenException => (403, exception.Message),
            UnAuthorizedException => (401, exception.Message),
            ServiceUnavailableException => (503, exception.Message),
            UnauthorizedAccessException => (401, exception.Message),
            _ when BrokenOff(exception, context) => (499, "Request cancelled."),
            _ => ((int)HttpStatusCode.InternalServerError,
                _environment.IsDevelopment() ? exception.ToString() : "An unexpected error occurred.")
        };

        if (status >= 500)
            _logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            _logger.LogInformation("Request {Method} {Path} failed with {Status}: {Message}",
                context.Request.Method, context.Request.Path, status, exception.Message);

        if (exception is not ValidationException)
            message = L(message);

        var response = new ResponseMessage<string>
        {
            StatusCode = status,
            ErrorCode = status,
            MessageType = MessageType.Error,
            ErrorMessage = message,
            TraceId = context.TraceIdentifier
        };

        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
    }
}

public static class ExceptionHandlerMiddlewareExtensions
{
    public static IApplicationBuilder UseCustomExceptionHandler(this IApplicationBuilder builder) =>
        builder.UseMiddleware<ExceptionHandlerMiddleware>();
}
