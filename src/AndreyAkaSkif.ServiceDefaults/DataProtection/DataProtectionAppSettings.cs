namespace AndreyAkaSkif.ServiceDefaults.DataProtection;

internal sealed record DataProtectionAppSettings
{
    public string KeysPath { get; init; } = string.Empty;
}
