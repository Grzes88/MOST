namespace Most.Infrastructure.Hosting;

/// <summary>
/// Trust of <c>X-Forwarded-For</c> / <c>X-Forwarded-Proto</c> from the reverse proxy in front of the API
/// (Azure Container Apps ingress), bound from <c>ForwardedHeaders</c>. Off by default: without a proxy
/// that overwrites the headers, a client could choose its own IP address and scheme.
/// </summary>
public sealed class ReverseProxyOptions
{
    public const string SectionName = "ForwardedHeaders";

    public bool Enabled { get; init; }
}
