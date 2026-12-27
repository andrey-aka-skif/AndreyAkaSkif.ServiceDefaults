using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AndreyAkaSkif.ServiceDefaults.PostgreSQL;

/// <summary>
/// Собирает версию PostgreSQL и последние миграции по переданным контекстам
/// </summary>
internal sealed class PostgreSqlDatabaseVersionCollector(IPostgreSqlVersionQuery query)
{
    public async Task<PostgreSqlDatabaseVersion> GetAsync(
        IReadOnlyCollection<DbContext> contexts,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexts);

        if (contexts.Count == 0)
            throw new ArgumentException(
                "Требуется хотя бы один контекст базы данных",
                nameof(contexts));

        var snapshot = contexts.ToArray();

        if (snapshot.Any(context => context is null))
            throw new ArgumentException(
                "Коллекция контекстов базы данных содержит null",
                nameof(contexts));

        cancellationToken.ThrowIfCancellationRequested();

        var server = await query
            .GetServerInfoAsync(snapshot[0], cancellationToken)
            .ConfigureAwait(false);

        var version = PostgreSqlVersionParser.Parse(server.FullVersion);
        var migrations = new Dictionary<string, string?>(StringComparer.Ordinal);

        foreach (var context in snapshot)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var historyTable = PostgreSqlHistoryTableResolver.Resolve(
                context,
                server.CurrentSchema);

            try
            {
                migrations[historyTable.Schema] = await query
                    .GetLastMigrationAsync(context, historyTable, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (PostgresException exception)
                when (exception.SqlState == PostgresErrorCodes.UndefinedTable)
            {
                migrations[historyTable.Schema] = null;
            }
        }

        return new PostgreSqlDatabaseVersion(version, server.FullVersion, migrations);
    }
}
