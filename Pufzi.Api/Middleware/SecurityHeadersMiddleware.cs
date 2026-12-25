namespace Pufzi.Api.Middleware;

public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(
        RequestDelegate next)
    {
        _next = next;
    }

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"] =
                "nosniff";

            headers["X-Frame-Options"] =
                "DENY";

            headers["Referrer-Policy"] =
                "no-referrer";

            var path = context.Request.Path;

            if (path.StartsWithSegments("/api") ||
                path.StartsWithSegments("/hubs") ||
                context.User.Identity?.IsAuthenticated == true)
            {
                headers["Cache-Control"] =
                    "no-store";

                headers["Content-Security-Policy"] =
                    "frame-ancestors 'none'";
            }

            return Task.CompletedTask;
        });

        return _next(context);
    }
}