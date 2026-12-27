using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.Tests;

public class VersionsEndpointTests
{
    [Theory]
    [InlineData("0.17.1+abc", "0.17.1")]
    [InlineData("0.0.0-sha-abc1234", "0.0.0")]
    [InlineData("18.7 (Debian 18.7-1.pgdg13+1)", "18.7")]
    [InlineData("1.2.3", "1.2.3")]
    [InlineData("1.2.3-rc.1+sha", "1.2.3")]
    [InlineData("  1.2.3+build  extra", "1.2.3")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    public void ReleaseVersionParser_Parse_ShouldReturnReleaseVersion(string fullVersion, string? expected)
    {
        // Act
        var actual = ReleaseVersionParser.Parse(fullVersion);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void VersionComponent_ShouldDeriveVersion_AndOmitDetailsWhenTheyAreNotSet()
    {
        // Arrange
        var details = new Dictionary<string, string?>
        {
            ["journal"] = "20261214221819_InitialJournal",
            ["empty"] = null,
        };

        // Act
        var withDetails = new VersionComponent("0.17.1+abc", details);
        var withoutDetails = new VersionComponent("0.0.0-sha-abc1234");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var withDetailsJson = JsonSerializer.Serialize(withDetails, options);
        var withoutDetailsJson = JsonSerializer.Serialize(withoutDetails, options);

        // Assert
        Assert.Equal("0.17.1", withDetails.Version);
        Assert.Equal("0.17.1+abc", withDetails.FullVersion);
        Assert.Contains("\"details\"", withDetailsJson, StringComparison.Ordinal);
        Assert.Contains("\"empty\":null", withDetailsJson, StringComparison.Ordinal);
        Assert.DoesNotContain("\"details\"", withoutDetailsJson, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadFullVersion_ShouldReadInformationalVersion_OfAssemblyByApplicationName()
    {
        // Arrange
        var assembly = typeof(VersionsEndpointTests).Assembly;
        var expected = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        var environment = new TestHostEnvironment(assembly.GetName().Name!);

        // Act
        var actual = ApplicationVersionReader.ReadFullVersion(environment);

        // Assert
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ReadFullVersion_ShouldReturnNull_WhenAssemblyIsNotFound()
    {
        // Arrange
        var environment = new TestHostEnvironment("Missing.Assembly.For.Versions.Tests");

        // Act
        var actual = ApplicationVersionReader.ReadFullVersion(environment);

        // Assert
        Assert.Null(actual);
    }

    [Fact]
    public void ReadFullVersion_ShouldReturnNull_WhenAssemblyHasNoInformationalVersion()
    {
        // Arrange
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("NoInformationalVersionAssembly"),
            AssemblyBuilderAccess.Run);

        // Act
        var actual = ApplicationVersionReader.ReadFullVersion(assembly);

        // Assert
        Assert.Null(actual);
    }

    [Fact]
    public async Task CollectAsync_ShouldReturnComponents_AndNullForUnavailableSources()
    {
        // Arrange
        var assembly = typeof(VersionsEndpointTests).Assembly;
        var environment = new TestHostEnvironment(assembly.GetName().Name!);
        var logger = new RecordingLogger<VersionsCollector>();
        var sources = new IVersionComponentSource[]
        {
            new DelegateVersionSource(
                "web",
                (_, _) => Task.FromResult<VersionComponent?>(
                    new VersionComponent("0.17.1+abc"))),
            new DelegateVersionSource(
                "none",
                (_, _) => Task.FromResult<VersionComponent?>(null)),
            new DelegateVersionSource(
                "fails",
                async (_, _) =>
                {
                    await Task.Yield();
                    throw new InvalidOperationException("Источник недоступен");
                }),
        };
        var collector = new VersionsCollector(
            environment,
            sources,
            Options.Create(new VersionsEndpointOptions()),
            logger);

        // Act
        var response = await collector.CollectAsync(
            new DefaultHttpContext(),
            TestContext.Current.CancellationToken);

        // Assert
        var expectedServerVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        Assert.Equal(expectedServerVersion, response.Server.FullVersion);
        Assert.Equal(
            ReleaseVersionParser.Parse(expectedServerVersion),
            response.Server.Version);
        Assert.Equal(3, response.Components.Count);
        Assert.Equal("0.17.1", response.Components["web"]?.Version);
        Assert.True(response.Components.ContainsKey("none"));
        Assert.Null(response.Components["none"]);
        Assert.True(response.Components.ContainsKey("fails"));
        Assert.Null(response.Components["fails"]);
        Assert.Contains(
            logger.Entries,
            entry => entry.Level == LogLevel.Warning && entry.Message.Contains("fails", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CollectAsync_ShouldPollSourcesInParallel()
    {
        // Arrange
        var environment = new TestHostEnvironment(typeof(VersionsEndpointTests).Assembly.GetName().Name!);
        var bothStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startedCount = 0;

        Task<VersionComponent?> WaitForBoth(CancellationToken cancellationToken)
            => WaitAsync(cancellationToken);

        async Task<VersionComponent?> WaitAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref startedCount) == 2)
                bothStarted.TrySetResult();

            await bothStarted.Task.WaitAsync(
                TimeSpan.FromSeconds(2),
                cancellationToken);
            return new VersionComponent("1.0.0");
        }

        var sources = new IVersionComponentSource[]
        {
            new DelegateVersionSource("first", (_, token) => WaitForBoth(token)),
            new DelegateVersionSource("second", (_, token) => WaitForBoth(token)),
        };
        var collector = new VersionsCollector(
            environment,
            sources,
            Options.Create(new VersionsEndpointOptions { Timeout = TimeSpan.FromSeconds(2) }),
            new RecordingLogger<VersionsCollector>());

        // Act
        var response = await collector.CollectAsync(
            new DefaultHttpContext(),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("1.0.0", response.Components["first"]?.Version);
        Assert.Equal("1.0.0", response.Components["second"]?.Version);
    }

    [Fact]
    public async Task CollectAsync_ShouldBoundSourceIgnoringToken_ByConfiguredTimeout()
    {
        // Arrange
        var environment = new TestHostEnvironment(typeof(VersionsEndpointTests).Assembly.GetName().Name!);
        var neverCompletes = new TaskCompletionSource<VersionComponent?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var logger = new RecordingLogger<VersionsCollector>();
        var source = new DelegateVersionSource("hanging", (_, _) => neverCompletes.Task);
        var collector = new VersionsCollector(
            environment,
            [source],
            Options.Create(new VersionsEndpointOptions { Timeout = TimeSpan.FromMilliseconds(50) }),
            logger);

        // Act
        var stopwatch = Stopwatch.StartNew();
        var response = await collector.CollectAsync(
            new DefaultHttpContext(),
            TestContext.Current.CancellationToken);
        stopwatch.Stop();

        // источник может упасть уже после таймаута: продолжение чтения не должно
        // оставить необработанное исключение процесса
        neverCompletes.SetException(new InvalidOperationException("Поздняя ошибка"));

        // Assert
        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromSeconds(2),
            $"Опрос должен завершиться по таймауту, фактически занял {stopwatch.Elapsed}");
        Assert.True(response.Components.ContainsKey("hanging"));
        Assert.Null(response.Components["hanging"]);
        Assert.Contains(
            logger.Entries,
            entry => entry.Level == LogLevel.Warning
                && entry.Message.Contains("hanging", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CollectAsync_ShouldPropagateClientCancellation_AndCancelSource()
    {
        // Arrange
        var environment = new TestHostEnvironment(typeof(VersionsEndpointTests).Assembly.GetName().Name!);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new DelegateVersionSource(
            "slow",
            async (_, cancellationToken) =>
            {
                started.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                    return null;
                }
                catch (OperationCanceledException)
                {
                    cancelled.TrySetResult();
                    throw;
                }
            });
        var collector = new VersionsCollector(
            environment,
            [source],
            Options.Create(new VersionsEndpointOptions { Timeout = TimeSpan.FromSeconds(10) }),
            new RecordingLogger<VersionsCollector>());
        using var requestCts = new CancellationTokenSource();

        // Act
        var collectTask = collector.CollectAsync(new DefaultHttpContext(), requestCts.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        requestCts.Cancel();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => collectTask);
        await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CollectAsync_ShouldReturnNullServerVersion_WhenAssemblyIsMissing()
    {
        // Arrange
        var environment = new TestHostEnvironment("Missing.Assembly.For.Versions.Tests");
        var collector = new VersionsCollector(
            environment,
            Array.Empty<IVersionComponentSource>(),
            Options.Create(new VersionsEndpointOptions()),
            new RecordingLogger<VersionsCollector>());

        // Act
        var response = await collector.CollectAsync(
            new DefaultHttpContext(),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(response.Server.Version);
        Assert.Null(response.Server.FullVersion);
        Assert.Empty(response.Components);
    }

    [Fact]
    public void AddVersionsEndpoint_ShouldRejectNonPositiveTimeout()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
        });
        builder.AddVersionsEndpoint(options => options.Timeout = TimeSpan.Zero);
        using var app = builder.Build();

        // Act & Assert
        Assert.Throws<OptionsValidationException>(
            () => app.Services.GetRequiredService<IOptions<VersionsEndpointOptions>>().Value);
    }

    [Fact]
    public void MapVersionsEndpoint_ShouldThrowInvalidOperationException_WhenAddWasNotCalled()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development,
        });
        using var app = builder.Build();

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => app.MapVersionsEndpoint());
    }

    private sealed class DelegateVersionSource(
        string name,
        Func<HttpContext, CancellationToken, Task<VersionComponent?>> getAsync)
        : IVersionComponentSource
    {
        public string Name { get; } = name;

        public Task<VersionComponent?> GetAsync(
            HttpContext context,
            CancellationToken cancellationToken)
            => getAsync(context, cancellationToken);
    }

    private sealed class TestHostEnvironment(string applicationName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = applicationName;

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception), exception));
    }
}
