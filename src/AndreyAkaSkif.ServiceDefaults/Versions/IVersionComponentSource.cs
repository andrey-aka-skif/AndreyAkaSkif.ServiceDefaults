using Microsoft.AspNetCore.Http;

namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Предоставляет сведения о версии компонента приложения для конечной точки версий
/// </summary>
public interface IVersionComponentSource
{
    /// <summary>
    /// Возвращает имя компонента в ответе конечной точки
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Получает сведения о версии компонента
    /// </summary>
    /// <param name="context">Контекст текущего HTTP-запроса.</param>
    /// <param name="cancellationToken">
    /// Токен отмены запроса клиентом и общего таймаута опроса компонентов.
    /// </param>
    /// <returns>
    /// Сведения о компоненте или <see langword="null"/>, если сведений нет.
    /// </returns>
    Task<VersionComponent?> GetAsync(HttpContext context, CancellationToken cancellationToken);
}
