using Microsoft.EntityFrameworkCore;

namespace AndreyAkaSkif.ServiceDefaults.PostgreSQL;

/// <summary>
/// Предоставляет метод получения версии PostgreSQL и последних применённых миграций
/// </summary>
public static class PostgreSqlDatabaseVersionReader
{
    /// <summary>
    /// Получает версию сервера PostgreSQL и последнюю применённую миграцию по каждой схеме
    /// </summary>
    /// <remarks>
    /// <para>
    /// Все контексты должны указывать на одну базу данных. Версия сервера читается один раз
    /// через соединение первого контекста.
    /// </para>
    /// <para>
    /// Схема таблицы истории миграций берётся из конфигурации контекста
    /// (<c>MigrationsHistoryTableSchema</c>), затем из схемы модели контекста, затем
    /// из <c>current_schema()</c> сервера. Если таблицы истории в схеме нет, для неё
    /// возвращается <see langword="null"/>; недоступность базы и прочие ошибки запросов
    /// пробрасываются вызывающему. Отмена запроса даёт
    /// <see cref="OperationCanceledException"/>.
    /// </para>
    /// </remarks>
    /// <param name="contexts">Контексты одной базы данных.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Версия сервера и последние миграции по схемам.</returns>
    /// <exception cref="ArgumentException">
    /// Выбрасывается, если коллекция <paramref name="contexts"/> пуста или содержит
    /// <see langword="null"/>.
    /// </exception>
    public static Task<PostgreSqlDatabaseVersion> GetAsync(
        IReadOnlyCollection<DbContext> contexts,
        CancellationToken cancellationToken = default)
        => new PostgreSqlDatabaseVersionCollector(new PostgreSqlVersionQuery())
            .GetAsync(contexts, cancellationToken);
}
