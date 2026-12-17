using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using PiProxy;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSystemd();

var authSection = builder.Configuration.GetSection(ProxyAuthOptions.SectionName);
builder.Services.Configure<ProxyAuthOptions>(authSection);
var authOptions = authSection.Get<ProxyAuthOptions>() ?? new ProxyAuthOptions();

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddHealthChecks();

// cloudflared/tailscaled run on this host, so every connection shows as loopback.
// Only loopback (the default KnownProxies) is trusted to supply X-Forwarded-For.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
});

// Fixed window per client IP; caps the cost of key-guessing or request floods on the Pi.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authOptions.RateLimitPermitLimit,
                Window = TimeSpan.FromSeconds(authOptions.RateLimitWindowSeconds),
                QueueLimit = 0,
            }));
});

var app = builder.Build();

// Must run before the limiter so RemoteIpAddress is the real client, not the local tunnel.
app.UseForwardedHeaders();

app.UseRateLimiter();

app.MapHealthChecks("/healthz");

// Everything except /healthz must present the shared secret sent by the Azure caller.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/healthz"),
    branch => branch.UseMiddleware<ApiKeyMiddleware>());

app.MapReverseProxy();

app.Run();
