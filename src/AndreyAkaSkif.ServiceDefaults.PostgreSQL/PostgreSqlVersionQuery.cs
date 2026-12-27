using System.Data;
using Microsoft.EntityFrameworkCore;

namespace AndreyAkaSkif.ServiceDefaults.PostgreSQL;

/// <summary>
/// Описывает сведения о сервере PostgreSQL
/// </summary>
internal sealed record PostgreSqlServerInfo(string FullVersion, string? CurrentSchema);

/// <summary>
/// Выполняет запросы к PostgreSQL, из которых собирается версия базы данных
/// </summary>
internal interface IPostgreSqlVersionQuery
{
    Task<PostgreSqlServerInfo> GetServerInfoAsync(
        DbContext context,
        CancellationToken cancellationToken);

    Task<string?> GetLastMigrationAsync(
        DbContext context,
        PostgreSqlHistoryTable historyTable,
        CancellationToken cancellationToken);
}

/// <summary>
/// Читает версию сервера PostgreSQL и последнюю миграцию через соединение контекста
/// </summary>
internal sealed class PostgreSqlVersionQuery : IPostgreSqlVersionQuery
{
    private const string ServerInfoSql =
        "SELECT current_setting('server_version'), current_schema()";

    public async Task<PostgreSqlServerInfo> GetServerInfoAsync(
        DbContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = ServerInfoSql;

            await using var reader = await command
                .ExecuteReaderAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                throw new InvalidOperationException(
                    "PostgreSQL не вернул сведения о версии сервера");

            var fullVersion = reader.GetString(0);
            var currentSchema = reader.IsDBNull(1) ? null : reader.GetString(1);

            return new PostgreSqlServerInfo(fullVersion, currentSchema);
        }
        finally
        {
            if (shouldClose)
                await connection.CloseAsync().ConfigureAwait(false);
        }
    }

    public async Task<string?> GetLastMigrationAsync(
        DbContext context,
        PostgreSqlHistoryTable historyTable,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(historyTable);

        var connection = context.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var column = QuoteIdentifier(historyTable.MigrationIdColumnName);

            using var command = connection.CreateCommand();
            command.CommandText =
                $"SELECT {column} "
                + $"FROM {QuoteIdentifier(historyTable.Schema)}."
                + $"{QuoteIdentifier(historyTable.TableName)} "
                + $"ORDER BY {column} DESC LIMIT 1";

            var result = await command
                .ExecuteScalarAsync(cancellationToken)
                .ConfigureAwait(false);

            return result as string;
        }
        finally
        {
            if (shouldClose)
                await connection.CloseAsync().ConfigureAwait(false);
        }
    }

    private static string QuoteIdentifier(string identifier)
        => $"\"{identifier.Replace("\"", "\"\"")}\"";
}
