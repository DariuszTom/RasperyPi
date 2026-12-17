using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace PiProxy;

public sealed class ApiKeyMiddleware(RequestDelegate next, IOptions<ProxyAuthOptions> options, ILogger<ApiKeyMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var opts = options.Value;

        if (string.IsNullOrWhiteSpace(opts.ApiKey))
        {
            logger.LogError("ProxyAuth:ApiKey is not configured; refusing all proxied requests.");
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        if (!context.Request.Headers.TryGetValue(opts.HeaderName, out var provided) ||
            !FixedTimeEquals(provided.ToString(), opts.ApiKey))
        {
            logger.LogWarning("Rejected request from {RemoteIp} to {Path}: missing or invalid API key.",
                context.Connection.RemoteIpAddress, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next(context);
    }

    // Hashing first makes the comparison length-independent, so key length is not observable via timing.
    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(a)),
            SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}
