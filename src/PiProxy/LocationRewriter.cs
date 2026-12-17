using Yarp.ReverseProxy.Configuration;

namespace PiProxy;

/// <summary>
/// Rewrites upstream <c>Location</c> headers so redirects point back at this proxy
/// (public scheme/host + route prefix) instead of the Azure hostname behind it.
/// </summary>
internal sealed class LocationRewriter
{
    private static readonly string[] AzureSuffixes =
    [
        ".azurecontainerapps.io",
        ".azurewebsites.net",
        ".azurefd.net",
        ".azure-api.net",
        ".azurestaticapps.net",
        ".cloudapp.azure.com",
        ".trafficmanager.net",
    ];

    private readonly string _prefix;
    private readonly HashSet<string> _upstreamHosts;

    private LocationRewriter(string prefix, HashSet<string> upstreamHosts)
    {
        _prefix = prefix;
        _upstreamHosts = upstreamHosts;
    }

    public static LocationRewriter? Create(RouteConfig? route, ClusterConfig? cluster)
    {
        if (route is null || cluster is null)
        {
            return null;
        }

        var hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var destination in cluster.Destinations?.Values ?? [])
        {
            if (Uri.TryCreate(destination.Address, UriKind.Absolute, out var uri))
            {
                hosts.Add(uri.Host);
            }
        }

        // Mirrors the route's PathRemovePrefix so "/foo" from upstream becomes "/<prefix>/foo".
        var prefix = route.Transforms?
            .Select(t => t.TryGetValue("PathRemovePrefix", out var p) ? p : null)
            .FirstOrDefault(p => !string.IsNullOrEmpty(p))?
            .TrimEnd('/') ?? string.Empty;

        return new LocationRewriter(prefix, hosts);
    }

    public void Rewrite(HttpContext context)
    {
        var response = context.Response;
        var location = response.Headers.Location.ToString();
        if (string.IsNullOrEmpty(location))
        {
            return;
        }

        var request = context.Request;

        if (Uri.TryCreate(location, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            if (IsUpstreamHost(absolute.Host))
            {
                response.Headers.Location = $"{request.Scheme}://{request.Host}{_prefix}{absolute.PathAndQuery}{absolute.Fragment}";
            }

            return;
        }

        // Root-relative redirect: re-attach the prefix that PathRemovePrefix stripped on the way in.
        if (_prefix.Length > 0 && location.StartsWith('/') && !location.StartsWith("//", StringComparison.Ordinal))
        {
            response.Headers.Location = _prefix + location;
        }
    }

    private bool IsUpstreamHost(string host) =>
        _upstreamHosts.Contains(host)
        || AzureSuffixes.Any(s => host.EndsWith(s, StringComparison.OrdinalIgnoreCase));
}
