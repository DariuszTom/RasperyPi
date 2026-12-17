using Microsoft.Extensions.Primitives;

namespace PiProxy;

/// <summary>
/// Response headers that reveal the upstream hosting platform (Azure / IIS / ASP.NET).
/// Everything here is removed before the response leaves the Pi so callers only ever see this proxy.
/// </summary>
internal static class UpstreamFingerprintHeaders
{
    public static readonly string[] Names =
    [
        "Server",
        "Via",
        "X-Powered-By",
        "X-AspNet-Version",
        "X-AspNetMvc-Version",
        "Request-Context",
        "Request-Id",
        "X-Azure-Ref",
        "X-Azure-RequestChain",
        "X-Azure-SocketIP",
        "X-Azure-FDID",
        "X-MSEdge-Ref",
        "X-Cache",
        "X-FD-HealthProbe",
        "X-ARR-LOG-ID",
        "X-Site-Deployment-Id",
        "X-Served-By",
        "Alt-Svc",
    ];

    // Azure services stamp many headers with these prefixes (x-ms-request-id, x-ms-routing-name, ...).
    private static readonly string[] Prefixes = ["x-ms-", "x-azure-"];

    // App Service / Front Door sticky-session cookies.
    private static readonly string[] CookiePrefixes = ["ARRAffinity", "ARRAffinitySameSite", "TiPMix", "x-ms-routing-name"];

    public static void Scrub(HttpResponse response)
    {
        var headers = response.Headers;

        foreach (var name in headers.Keys.ToArray())
        {
            if (Prefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            {
                headers.Remove(name);
            }
        }

        if (headers.TryGetValue("Set-Cookie", out var cookies) && cookies.Count > 0)
        {
            var kept = cookies
                .Where(c => c is not null && !CookiePrefixes.Any(p => c.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                .ToArray();

            if (kept.Length == 0)
            {
                headers.Remove("Set-Cookie");
            }
            else if (kept.Length != cookies.Count)
            {
                headers["Set-Cookie"] = new StringValues(kept);
            }
        }
    }
}
