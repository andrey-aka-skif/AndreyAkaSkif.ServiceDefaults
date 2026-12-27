using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class PostgreSqlDatabaseVersionTests
{
    private const string ConnectionString = "Host=localhost;Database=test";

    [Theory]
    [InlineData("18.7 (Debian 18.7-1.pgdg13+1)", "18.7")]
    [InlineData("17.2", "17.2")]
    [InlineData("16.4+sha", "16.4")]
    [InlineData("15.0-beta1", "15.0")]
    public void PostgreSqlVersionParser_Parse_ShouldReturnReleaseVersion(
        string fullVersion,
        string expected)
    {
        // Act
        var actual = PostgreSqlVersionParser.Parse(fullVersion);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Resolve_ShouldPreferConfiguredHistorySchema_OverModelAndServerSchema()
    {
        // Arrange
        using var context = new ModelSchemaContext(
            CreateOptions<ModelSchemaContext>(historySchema: "journal"));

        // Act
        var table = PostgreSqlHistoryTableResolver.Resolve(context, "public");

        // Assert
        Assert.Equal("journal", table.Schema);
        Assert.Equal("__EFMigrationsHistory", table.TableName);
        Assert.Equal("MigrationId", table.MigrationIdColumnName);
    }

    [Fact]
    public void Resolve_ShouldUseCustomHistoryTableName_WhenItIsConfigured()
    {
        // Arrange
        using var context = new ModelSchemaContext(
            CreateOptions<ModelSchemaContext>(historySchema: "journal", historyTable: "Migrations"));

        // Act
        var table = PostgreSqlHistoryTableResolver.Resolve(context, "public");

        // Assert
        Assert.Equal("journal", table.Schema);
        Assert.Equal("Migrations", table.TableName);
        Assert.Equal("MigrationId", table.MigrationIdColumnName);
    }

    [Fact]
    public void Resolve_ShouldUseModelDefaultSchema_WhenHistorySchemaIsNotConfigured()
    {
        // Arrange
        using var context = new ModelSchemaContext(CreateOptions<ModelSchemaContext>());

        // Act
        var table = PostgreSqlHistoryTableResolver.Resolve(context, "public");

        // Assert
        Assert.Equal("identity", table.Schema);
    }

    [Fact]
    public void Resolve_ShouldUseServerCurrentSchema_WhenSchemaIsNotConfiguredInContextAndModel()
    {
        // Arrange
        using var context = new PlainContext(CreateOptions<PlainContext>());

        // Act
        var table = PostgreSqlHistoryTableResolver.Resolve(context, "app");

        // Assert
        Assert.Equal("app", table.Schema);
    }

    [Fact]
    public void Resolve_ShouldThrowInvalidOperationException_WhenSchemaIsUnknown()
    {
        // Arrange
        using var context = new PlainContext(CreateOptions<PlainContext>());

        // Act & Assert
        Assert.Throws<InvalidOperationException>(
            () => PostgreSqlHistoryTableResolver.Resolve(context, null));
    }

    [Fact]
    public async Task GetAsync_ShouldReadServerInfoOnce_AndLastMigrationForEachSchema()
    {
        // Arrange
        using var journalContext = new PlainContext(
            CreateOptions<PlainContext>(historySchema: "journal"));
        using var identityContext = new ModelSchemaContext(
            CreateOptions<ModelSchemaContext>());
        var query = new FakeVersionQuery
        {
            ServerInfo = new PostgreSqlServerInfo(
                "18.7 (Debian 18.7-1.pgdg13+1)",
                "public"),
            LastMigration = (historyTable, _) => Task.FromResult<string?>(
                historyTable.Schema switch
                {
                    "journal" => "20261214221819_InitialJournal",
                    "identity" => "20261225161910_AddDisplayNameAndRoles",
                    _ => "unexpected",
                }),
        };
        var collector = new PostgreSqlDatabaseVersionCollector(query);

        // Act
        var result = await collector.GetAsync(
            [journalContext, identityContext],
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("18.7", result.Version);
        Assert.Equal("18.7 (Debian 18.7-1.pgdg13+1)", result.FullVersion);
        Assert.Equal(1, query.ServerInfoCalls);
        Assert.Same(journalContext, query.ServerInfoContext);
        Assert.Equal(2, query.MigrationCalls.Count);
        Assert.Equal("journal", query.MigrationCalls[0].Table.Schema);
        Assert.Equal("identity", query.MigrationCalls[1].Table.Schema);
        Assert.Equal("20261214221819_InitialJournal", result.Migrations["journal"]);
        Assert.Equal("20261225161910_AddDisplayNameAndRoles", result.Migrations["identity"]);
    }

    [Fact]
    public async Task GetAsync_ShouldUseServerCurrentSchema_ForContextWithoutOwnSchema()
    {
        // Arrange
        using var context = new PlainContext(CreateOptions<PlainContext>());
        var query = new FakeVersionQuery
        {
            ServerInfo = new PostgreSqlServerInfo("17.2", "app"),
            LastMigration = (_, _) => Task.FromResult<string?>("20260101000000_Initial"),
        };
        var collector = new PostgreSqlDatabaseVersionCollector(query);

        // Act
        var result = await collector.GetAsync(
            [context],
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("20260101000000_Initial", result.Migrations["app"]);
        Assert.Equal("app", query.MigrationCalls[0].Table.Schema);
    }

    [Fact]
    public async Task GetAsync_ShouldReturnNullForSchema_WhenHistoryTableDoesNotExist()
    {
        // Arrange
        using var journalContext = new PlainContext(
            CreateOptions<PlainContext>(historySchema: "journal"));
        using var identityContext = new ModelSchemaContext(
            CreateOptions<ModelSchemaContext>());
        var query = new FakeVersionQuery
        {
            ServerInfo = new PostgreSqlServerInfo("18.7", "public"),
            LastMigration = (historyTable, _) => historyTable.Schema == "journal"
                ? throw new PostgresException(
                    "relation does not exist",
                    "ERROR",
                    "ERROR",
                    PostgresErrorCodes.UndefinedTable)
                : Task.FromResult<string?>("20261225161910_AddDisplayNameAndRoles"),
        };
        var collector = new PostgreSqlDatabaseVersionCollector(query);

        // Act
        var result = await collector.GetAsync(
            [journalContext, identityContext],
            TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.Migrations.ContainsKey("journal"));
        Assert.Null(result.Migrations["journal"]);
        Assert.Equal(
            "20261225161910_AddDisplayNameAndRoles",
            result.Migrations["identity"]);
    }

    [Fact]
    public async Task GetAsync_ShouldPropagateNonUndefinedTablePostgresError()
    {
        // Arrange
        using var context = new PlainContext(CreateOptions<PlainContext>(historySchema: "journal"));
        var query = new FakeVersionQuery
        {
            ServerInfo = new PostgreSqlServerInfo("18.7", "public"),
            LastMigration = (_, _) => throw new PostgresException(
                "permission denied",
                "ERROR",
                "ERROR",
                PostgresErrorCodes.InsufficientPrivilege),
        };
        var collector = new PostgreSqlDatabaseVersionCollector(query);

        // Act & Assert
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => collector.GetAsync([context], TestContext.Current.CancellationToken));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, exception.SqlState);
    }

    [Fact]
    public async Task GetAsync_ShouldPropagateQueryFailure()
    {
        // Arrange
        using var context = new PlainContext(CreateOptions<PlainContext>(historySchema: "journal"));
        var query = new FakeVersionQuery
        {
            ServerInfo = new PostgreSqlServerInfo("18.7", "public"),
            LastMigration = (_, _) => throw new NpgsqlException("connection broken"),
        };
        var collector = new PostgreSqlDatabaseVersionCollector(query);

        // Act & Assert
        await Assert.ThrowsAsync<NpgsqlException>(
            () => collector.GetAsync([context], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetAsync_ShouldThrowOperationCanceledException_WhenTokenIsCanceled()
    {
        // Arrange
        using var context = new PlainContext(CreateOptions<PlainContext>(historySchema: "journal"));
        var query = new FakeVersionQuery
        {
            ServerInfo = new PostgreSqlServerInfo("18.7", "public"),
            LastMigration = (_, _) => Task.FromResult<string?>("migration"),
        };
        var collector = new PostgreSqlDatabaseVersionCollector(query);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => collector.GetAsync([context], cts.Token));
        Assert.Equal(0, query.ServerInfoCalls);
    }

    [Fact]
    public async Task GetAsync_ShouldPropagateCancellation_FromQuery()
    {
        // Arrange
        using var context = new PlainContext(CreateOptions<PlainContext>(historySchema: "journal"));
        using var cts = new CancellationTokenSource();
        var query = new FakeVersionQuery
        {
            ServerInfo = new PostgreSqlServerInfo("18.7", "public"),
            LastMigration = async (_, cancellationToken) =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                return null;
            },
        };
        var collector = new PostgreSqlDatabaseVersionCollector(query);

        // Act
        var task = collector.GetAsync([context], cts.Token);
        cts.Cancel();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task GetAsync_ShouldRejectEmptyContextCollection()
    {
        // Arrange
        var collector = new PostgreSqlDatabaseVersionCollector(new FakeVersionQuery());

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => collector.GetAsync([], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetAsync_ShouldRejectNullContext()
    {
        // Arrange
        var collector = new PostgreSqlDatabaseVersionCollector(new FakeVersionQuery());
        DbContext[] contexts = [null!];

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(
            () => collector.GetAsync(contexts, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetAsync_ShouldThrowFromRealQuery_WhenDatabaseIsUnavailable()
    {
        // Arrange
        // закрытый порт loopback: соединение отвергается сразу, живая база не нужна
        var options = new DbContextOptionsBuilder<PlainContext>()
            .UseNpgsql(
                "Host=127.0.0.1;Port=1;Database=test;Username=test;Password=test;"
                + "Timeout=1;Command Timeout=1;Pooling=false")
            .Options;
        using var context = new PlainContext(options);
        var stopwatch = Stopwatch.StartNew();

        // Act & Assert
        await Assert.ThrowsAnyAsync<Exception>(
            () => PostgreSqlDatabaseVersionReader.GetAsync(
                [context],
                TestContext.Current.CancellationToken));
        stopwatch.Stop();
        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromSeconds(10),
            $"Запрос к недоступной базе не должен зависать, фактически занял {stopwatch.Elapsed}");
    }

    private static DbContextOptions<TContext> CreateOptions<TContext>(
        string? historySchema = null,
        string? historyTable = null)
        where TContext : DbContext
    {
        var optionsBuilder = new DbContextOptionsBuilder<TContext>();

        optionsBuilder.UseNpgsql(
            ConnectionString,
            npgsql =>
            {
                if (historySchema is not null || historyTable is not null)
                    npgsql.MigrationsHistoryTable(
                        historyTable ?? "__EFMigrationsHistory",
                        historySchema);
            });

        return optionsBuilder.Options;
    }

    private sealed class PlainContext(DbContextOptions<PlainContext> options)
        : DbContext(options);

    private sealed class ModelSchemaContext(DbContextOptions<ModelSchemaContext> options)
        : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.HasDefaultSchema("identity");
    }

    private sealed class FakeVersionQuery : IPostgreSqlVersionQuery
    {
        public PostgreSqlServerInfo ServerInfo { get; set; } =
            new("18.7", "public");

        public Func<PostgreSqlHistoryTable, CancellationToken, Task<string?>> LastMigration
        {
            get;
            set;
        } = (_, _) => Task.FromResult<string?>(null);

        public int ServerInfoCalls { get; private set; }

        public DbContext? ServerInfoContext { get; private set; }

        public List<(DbContext Context, PostgreSqlHistoryTable Table)> MigrationCalls { get; } = [];

        public Task<PostgreSqlServerInfo> GetServerInfoAsync(
            DbContext context,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ServerInfoCalls++;
            ServerInfoContext = context;

            return Task.FromResult(ServerInfo);
        }

        public Task<string?> GetLastMigrationAsync(
            DbContext context,
            PostgreSqlHistoryTable historyTable,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            MigrationCalls.Add((context, historyTable));

            return LastMigration(historyTable, cancellationToken);
        }
    }
}
