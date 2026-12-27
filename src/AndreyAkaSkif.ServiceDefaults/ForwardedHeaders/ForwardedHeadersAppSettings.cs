namespace AndreyAkaSkif.ServiceDefaults.ForwardedHeaders;

internal sealed record ForwardedHeadersAppSettings
{
    public string[] KnownProxies { get; init; } = [];
    public string[] KnownNetworks { get; init; } = [];
}
