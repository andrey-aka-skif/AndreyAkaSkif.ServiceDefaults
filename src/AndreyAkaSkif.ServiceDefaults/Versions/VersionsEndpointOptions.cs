namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Задаёт параметры конечной точки версий компонентов
/// </summary>
public sealed class VersionsEndpointOptions
{
    /// <summary>
    /// Возвращает или задаёт общий таймаут опроса компонентов
    /// </summary>
    /// <remarks>
    /// По умолчанию — три секунды. Значение должно быть положительным:
    /// иначе приложение не стартует.
    /// </remarks>
    public TimeSpan Timeout { get; set; } = VersionsEndpointDefaults.DefaultTimeout;
}
