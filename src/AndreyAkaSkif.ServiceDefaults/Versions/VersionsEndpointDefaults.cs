namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Определяет значения по умолчанию для конечной точки версий компонентов
/// </summary>
public static class VersionsEndpointDefaults
{
    /// <summary>
    /// Адрес конечной точки версий компонентов
    /// </summary>
    public const string Endpoint = "/versions";

    /// <summary>
    /// Таймаут опроса компонентов по умолчанию — три секунды
    /// </summary>
    public static TimeSpan DefaultTimeout { get; } = TimeSpan.FromSeconds(3);
}
