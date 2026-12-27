using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Собирает сведения о версии приложения и зарегистрированных компонентов
/// </summary>
internal sealed class VersionsCollector(
    IHostEnvironment environment,
    IEnumerable<IVersionComponentSource> sources,
    IOptions<VersionsEndpointOptions> options,
    ILogger<VersionsCollector> logger)
{
    private static readonly IReadOnlyDictionary<string, VersionComponent?> EmptyComponents =
        new Dictionary<string, VersionComponent?>(StringComparer.Ordinal);

    private static readonly Action<ILogger, string, Exception?> SourceFailed =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId(1, nameof(SourceFailed)),
            "Источник версии компонента {Component} завершился ошибкой");

    private static readonly Action<ILogger, string, TimeSpan, Exception?> SourceTimedOut =
        LoggerMessage.Define<string, TimeSpan>(
            LogLevel.Warning,
            new EventId(2, nameof(SourceTimedOut)),
            "Опрос компонента {Component} превысил таймаут {Timeout}");

    public async Task<VersionsResponse> CollectAsync(
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var server = new VersionComponent(ApplicationVersionReader.ReadFullVersion(environment));
        var sourceList = sources.ToArray();

        if (sourceList.Length == 0)
            return new VersionsResponse(server, EmptyComponents);

        var timeout = options.Value.Timeout;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        var timeoutToken = timeoutCts.Token;

        var tasks = sourceList
            .Select(source => GetComponentAsync(source, httpContext, timeout, timeoutToken))
            .ToArray();

        var results = await Task.WhenAll(tasks).ConfigureAwait(false);

        var components = new Dictionary<string, VersionComponent?>(StringComparer.Ordinal);
        for (var index = 0; index < sourceList.Length; index++)
            components[sourceList[index].Name] = results[index];

        return new VersionsResponse(server, components);

        async Task<VersionComponent?> GetComponentAsync(
            IVersionComponentSource source,
            HttpContext context,
            TimeSpan configuredTimeout,
            CancellationToken timeoutToken)
        {
            Task<VersionComponent?> task;

            try
            {
                task = source.GetAsync(context, timeoutToken)
                    ?? Task.FromResult<VersionComponent?>(null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                if (cancellationToken.IsCancellationRequested)
                    cancellationToken.ThrowIfCancellationRequested();

                SourceFailed(logger, source.Name, exception);
                return null;
            }

            try
            {
                return await task.WaitAsync(timeoutToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                ObserveFault(task);
                throw;
            }
            catch (OperationCanceledException) when (timeoutToken.IsCancellationRequested)
            {
                ObserveFault(task);
                SourceTimedOut(logger, source.Name, configuredTimeout, null);
                return null;
            }
            catch (Exception exception)
            {
                ObserveFault(task);
                if (cancellationToken.IsCancellationRequested)
                    cancellationToken.ThrowIfCancellationRequested();

                SourceFailed(logger, source.Name, exception);
                return null;
            }
        }
    }

    // источник мог не отреагировать на токен таймаута и упасть позже: без чтения Exception
    // задача стала бы необработанным исключением процесса
    private static void ObserveFault(Task task)
    {
        if (task.IsCompleted)
            return;

        _ = task.ContinueWith(
            static completed => _ = completed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }
}
