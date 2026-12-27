using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace AndreyAkaSkif.ServiceDefaults.PostgreSQL;

/// <summary>
/// Определяет схему и имя таблицы истории миграций контекста
/// </summary>
internal sealed record PostgreSqlHistoryTable(
    string Schema,
    string TableName,
    string MigrationIdColumnName);

/// <summary>
/// Выбирает схему и имя таблицы истории миграций из конфигурации контекста
/// </summary>
internal static class PostgreSqlHistoryTableResolver
{
    private const string DefaultTableName = "__EFMigrationsHistory";
    private const string DefaultMigrationIdColumnName = "MigrationId";

    public static PostgreSqlHistoryTable Resolve(DbContext context, string? serverCurrentSchema)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Npgsql хранит настройки в собственном расширении — производном от
        // RelationalOptionsExtension, поэтому FindExtension по базовому типу его не видит
        var relationalOptions = RelationalOptionsExtension.Extract(
            context.GetService<IDbContextOptions>());

        var schema = relationalOptions?.MigrationsHistoryTableSchema;

        if (string.IsNullOrWhiteSpace(schema))
            schema = context.Model.GetDefaultSchema();

        if (string.IsNullOrWhiteSpace(schema))
            schema = serverCurrentSchema;

        if (string.IsNullOrWhiteSpace(schema))
            throw new InvalidOperationException(
                "Не удалось определить схему таблицы истории миграций: "
                + "она не задана в конфигурации контекста, модели и не получена от сервера");

        var tableName = relationalOptions?.MigrationsHistoryTableName;

        if (string.IsNullOrWhiteSpace(tableName))
            tableName = DefaultTableName;

        return new PostgreSqlHistoryTable(schema, tableName, DefaultMigrationIdColumnName);
    }
}
