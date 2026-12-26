using System.Net;
using System.Text.Json;
using System.Globalization;
using Pufzi.Api.Security;
using Pufzi.Services.Messaging.Security;

namespace Pufzi.Api.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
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
        catch (OperationCanceledException)
            when (context.RequestAborted.IsCancellationRequested)
        {
            // Clientul a anulat cererea.
        }
        catch (BadHttpRequestException exception)
            when (exception.StatusCode is >= 400 and < 500)
        {
            _logger.LogWarning(
                "An invalid HTTP request was rejected. " +
                "StatusCode: {StatusCode}. TraceId: {TraceId}",
                exception.StatusCode,
                context.TraceIdentifier);

            var message =
                exception.StatusCode ==
                    StatusCodes.Status413PayloadTooLarge
                    ? "Dimensiunea maximă a cererii a fost depășită."
                    : "Cererea HTTP este invalidă.";

            await WriteErrorResponseAsync(
                context,
                (HttpStatusCode)exception.StatusCode,
                message);
        }
        catch (ChatRateLimitExceededException exception)
        {
            if (!context.Response.HasStarted)
            {
                context.Response.Headers["Retry-After"] =
                    Math.Max(
                            1,
                            Math.Ceiling(
                                exception.RetryAfter.TotalSeconds))
                        .ToString(
                            CultureInfo.InvariantCulture);

                await WriteErrorResponseAsync(
                    context,
                    HttpStatusCode.TooManyRequests,
                    exception.Message);
            }
        }
        catch (ChatActorForbiddenException exception)
        {
            _logger.LogWarning(
                "An unauthorized messaging context was rejected. " +
                "TraceId: {TraceId}",
                context.TraceIdentifier);

            await WriteErrorResponseAsync(
                context,
                HttpStatusCode.Forbidden,
                exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(
                "An unauthorized request was rejected.");

            await WriteErrorResponseAsync(
                context,
                HttpStatusCode.Unauthorized,
                exception.Message);
        }
        catch (KeyNotFoundException exception)
        {
            _logger.LogWarning(
                "A requested resource was not found.");

            await WriteErrorResponseAsync(
                context,
                HttpStatusCode.NotFound,
                exception.Message);
        }
        catch (ArgumentException)
        {
            _logger.LogWarning(
                "An invalid request argument was rejected. " +
                "TraceId: {TraceId}",
                context.TraceIdentifier);

            await WriteErrorResponseAsync(
                context,
                HttpStatusCode.BadRequest,
                "Datele furnizate sunt invalide.");
        }
        catch (InvalidOperationException exception)
        {
            _logger.LogWarning(
                "An invalid operation was rejected.");

            await WriteErrorResponseAsync(
                context,
                HttpStatusCode.BadRequest,
                exception.Message);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "An unhandled exception occurred.");

            await WriteErrorResponseAsync(
                context,
                HttpStatusCode.InternalServerError,
                "A apărut o eroare internă. Încearcă din nou.");
        }
    }

    private static async Task WriteErrorResponseAsync(
        HttpContext context,
        HttpStatusCode statusCode,
        string message)
    {
        if (context.Response.HasStarted)
        {
            context.Abort();
            return;
        }

        context.Response.ContentLength = null;

        context.Response.Headers.Remove("Content-Disposition");

        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/json";

        var response = new
        {
            statusCode = (int)statusCode,
            message
        };

        var json = JsonSerializer.Serialize(response);

        await context.Response.WriteAsync(json);
    }
}