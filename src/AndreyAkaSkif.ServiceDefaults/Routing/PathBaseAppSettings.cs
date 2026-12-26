namespace AndreyAkaSkif.ServiceDefaults.Routing;

internal sealed record PathBaseAppSettings
{
    public string Path { get; init; } = string.Empty;
    public bool AllowUnprefixed { get; init; }
}
