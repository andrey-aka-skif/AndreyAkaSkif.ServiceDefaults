using System.Text.Json.Serialization;

namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Описывает версию компонента приложения
/// </summary>
public sealed class VersionComponent
{
    /// <summary>
    /// Создаёт сведения о версии компонента по полной строке версии
    /// </summary>
    /// <param name="fullVersion">
    /// Полная строка версии как её вернул источник, например
    /// <c>0.17.1+abc</c>, <c>0.0.0-sha-abc1234</c> или
    /// <c>18.7 (Debian 18.7-1.pgdg13+1)</c>. <see langword="null"/> допустим,
    /// если источник не смог определить версию.
    /// </param>
    /// <param name="details">
    /// Дополнительные сведения источника в виде пар «ключ — значение».
    /// Например, для базы данных это последние применённые миграции.
    /// </param>
    public VersionComponent(
        string? fullVersion,
        IReadOnlyDictionary<string, string?>? details = null)
    {
        FullVersion = fullVersion;
        Version = ReleaseVersionParser.Parse(fullVersion);
        Details = details;
    }

    /// <summary>
    /// Возвращает версию выпуска: полную строку без части после <c>+</c>
    /// и без суффикса после <c>-</c>
    /// </summary>
    /// <remarks>
    /// Для строки с пробелом, как у PostgreSQL, берётся первое слово.
    /// Если полная версия не задана, значение равно <see langword="null"/>.
    /// </remarks>
    public string? Version { get; }

    /// <summary>
    /// Возвращает полную строку версии в том виде, в каком её вернул источник
    /// </summary>
    public string? FullVersion { get; }

    /// <summary>
    /// Возвращает дополнительные сведения о компоненте
    /// </summary>
    /// <remarks>
    /// В JSON поле не выводится, если сведения не заданы. Значения могут быть
    /// <see langword="null"/>, если для ключа сведений нет.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string?>? Details { get; }
}
