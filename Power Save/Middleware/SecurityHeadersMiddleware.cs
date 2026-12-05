namespace Power_Save.Middleware;

/// <summary>
/// Adds defensive HTTP security headers to API responses while preserving Swagger UI functionality.
/// </summary>
public class SecurityHeadersMiddleware
{
    private const string ApiContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";

    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["X-Frame-Options"] = "SAMEORIGIN";

        // Swagger UI relies on embedded inline scripts and styles; exempt /swagger so docs stay usable.
        if (!context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase))
        {
            headers["Content-Security-Policy"] = ApiContentSecurityPolicy;
        }

        await _next(context);
    }
}
