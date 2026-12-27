namespace AndreyAkaSkif.ServiceDefaults.PostgreSQL;

/// <summary>
/// Описывает версию сервера PostgreSQL и последние применённые миграции по схемам
/// </summary>
public sealed record PostgreSqlDatabaseVersion
{
    /// <summary>
    /// Создаёт сведения о версии базы данных и миграциях
    /// </summary>
    /// <param name="version">Версия выпуска PostgreSQL.</param>
    /// <param name="fullVersion">Полная строка версии сервера как её вернул PostgreSQL.</param>
    /// <param name="migrations">
    /// Последняя применённая миграция по имени схемы; <see langword="null"/>
    /// означает, что таблицы истории миграций в схеме нет или в ней нет записей.
    /// </param>
    public PostgreSqlDatabaseVersion(
        string version,
        string fullVersion,
        IReadOnlyDictionary<string, string?> migrations)
    {
        Version = version;
        FullVersion = fullVersion;
        Migrations = migrations;
    }

    /// <summary>
    /// Возвращает версию выпуска PostgreSQL: первое слово полной строки
    /// без суффикса после <c>-</c> и части после <c>+</c>
    /// </summary>
    public string Version { get; }

    /// <summary>
    /// Возвращает полную строку версии сервера, например
    /// <c>18.7 (Debian 18.7-1.pgdg13+1)</c>
    /// </summary>
    public string FullVersion { get; }

    /// <summary>
    /// Возвращает последнюю применённую миграцию по каждой схеме
    /// </summary>
    /// <remarks>
    /// Ключ — имя схемы таблицы истории миграций, значение — наибольший
    /// <c>MigrationId</c> или <see langword="null"/>, если таблицы истории
    /// в схеме нет или в ней нет ни одной записи.
    /// </remarks>
    public IReadOnlyDictionary<string, string?> Migrations { get; }
}
