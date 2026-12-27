using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace AndreyAkaSkif.ServiceDefaults.Versions;

/// <summary>
/// Предоставляет методы расширения для конечной точки версий компонентов приложения
/// </summary>
public static class VersionsEndpointExtensions
{
    /// <summary>
    /// Регистрирует сервисы конечной точки версий компонентов приложения
    /// </summary>
    /// <remarks>
    /// <para>
    /// Конечная точка отдаёт версию сборки приложения в поле <c>server</c> и сводку
    /// зарегистрированных компонентов в поле <c>components</c>. Саму конечную точку
    /// добавляет парный метод <see cref="MapVersionsEndpoint"/>.
    /// </para>
    /// <para>
    /// Источники компонентов регистрируются приложением в DI как
    /// <see cref="IVersionComponentSource"/>. Опрос идёт параллельно с общим таймаутом;
    /// его значение задаёт <paramref name="configure"/>, по умолчанию — три секунды.
    /// </para>
    /// </remarks>
    /// <param name="builder">Построитель приложения.</param>
    /// <param name="configure">
    /// Необязательная настройка параметров конечной точки, например таймаута опроса.
    /// </param>
    /// <returns>
    /// Тот же экземпляр <paramref name="builder"/> для поддержки цепочки вызовов.
    /// </returns>
    public static IHostApplicationBuilder AddVersionsEndpoint(
        this IHostApplicationBuilder builder,
        Action<VersionsEndpointOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services
            .AddOptions<VersionsEndpointOptions>()
            .Validate(
                options => options.Timeout > TimeSpan.Zero,
                "Значение VersionsEndpointOptions:Timeout должно быть положительным")
            .ValidateOnStart();

        if (configure is not null)
            builder.Services.Configure(configure);

        builder.Services.TryAddSingleton<VersionsEndpointMarker>();
        builder.Services.TryAddScoped<VersionsCollector>();

        return builder;
    }

    /// <summary>
    /// Добавляет анонимную конечную точку <c>GET /versions</c> относительно базового пути
    /// </summary>
    /// <remarks>
    /// <para>
    /// Требует предварительного вызова <see cref="AddVersionsEndpoint"/>.
    /// </para>
    /// <para>
    /// Ответ содержит версию сборки приложения и сведения о зарегистрированных
    /// компонентах. Недоступный компонент или компонент, не уложившийся в таймаут,
    /// получает значение <see langword="null"/>; ответ при этом остаётся успешным.
    /// Отмена запроса клиентом прерывает опрос и пробрасывается.
    /// </para>
    /// <para>
    /// В спецификации OpenAPI конечная точка публикуется с тегом <c>Versions</c>.
    /// </para>
    /// </remarks>
    /// <param name="app">Экземпляр веб-приложения.</param>
    /// <returns>
    /// Тот же экземпляр <paramref name="app"/> для поддержки цепочки вызовов.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// Выбрасывается, если <see cref="AddVersionsEndpoint"/> не был вызван.
    /// </exception>
    public static WebApplication MapVersionsEndpoint(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Services.GetService<VersionsEndpointMarker>() is null)
            throw new InvalidOperationException(
                $"Требуется вызов {nameof(AddVersionsEndpoint)}()");

        app.MapGet(
                VersionsEndpointDefaults.Endpoint,
                static (HttpContext context, VersionsCollector collector) =>
                    collector.CollectAsync(context, context.RequestAborted))
            .WithTags("Versions")
            .AllowAnonymous();

        return app;
    }
}
