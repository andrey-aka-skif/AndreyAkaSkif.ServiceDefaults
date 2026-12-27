namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Описывает ответ конечной точки версий компонентов приложения
/// </summary>
public sealed class VersionsResponse
{
    /// <summary>
    /// Создаёт ответ по сведениям о сервере и компонентах
    /// </summary>
    /// <param name="server">Версия сборки приложения.</param>
    /// <param name="components">
    /// Сведения о компонентах по имени; <see langword="null"/> означает,
    /// что компонент недоступен или не успел ответить за таймаут.
    /// </param>
    public VersionsResponse(
        VersionComponent server,
        IReadOnlyDictionary<string, VersionComponent?> components)
    {
        Server = server;
        Components = components;
    }

    /// <summary>
    /// Возвращает версию сборки приложения
    /// </summary>
    public VersionComponent Server { get; }

    /// <summary>
    /// Возвращает сведения о зарегистрированных компонентах по имени
    /// </summary>
    public IReadOnlyDictionary<string, VersionComponent?> Components { get; }
}
