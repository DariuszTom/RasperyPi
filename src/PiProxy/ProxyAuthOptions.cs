namespace PiProxy;

public sealed class ProxyAuthOptions
{
    public const string SectionName = "ProxyAuth";

    /// <summary>Header the Azure caller must send. Defaults to X-Proxy-Key.</summary>
    public string HeaderName { get; set; } = "X-Proxy-Key";

    /// <summary>Shared secret. Set via env var ProxyAuth__ApiKey, never commit it.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Max requests per client IP within <see cref="RateLimitWindowSeconds"/>.</summary>
    public int RateLimitPermitLimit { get; set; } = 100;

    public int RateLimitWindowSeconds { get; set; } = 60;
}
