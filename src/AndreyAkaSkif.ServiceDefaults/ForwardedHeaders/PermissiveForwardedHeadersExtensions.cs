using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ForwardedHeadersValues = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders;

namespace AndreyAkaSkif.ServiceDefaults.ForwardedHeaders;

/// <summary>
/// Предоставляет методы расширения для обработки forwarded headers от любого узла сети
/// </summary>
public static class PermissiveForwardedHeadersExtensions
{
    /// <summary>
    /// Регистрирует обработку X-Forwarded-For и X-Forwarded-Proto с доверием любому узлу сети
    /// </summary>
    /// <remarks>
    /// <para>
    /// Метод очищает встроенный allowlist прокси и сетей, поэтому forwarded headers
    /// принимаются от любого адреса. Вариант предназначен только для изолированной сети,
    /// где приложение недоступно напрямую, а прокси перезаписывает входящие
    /// X-Forwarded-For и X-Forwarded-Proto. В остальных случаях используйте
    /// <see cref="ConfiguredForwardedHeadersExtensions.AddConfiguredForwardedHeaders"/>.
    /// </para>
    /// <para>
    /// Подключение в конвейер — <see cref="UsePermissiveForwardedHeaders"/>.
    /// </para>
    /// </remarks>
    /// <param name="builder">Построитель приложения</param>
    /// <returns>Тот же экземпляр <paramref name="builder"/> для поддержки цепочки вызовов</returns>
    public static IHostApplicationBuilder AddPermissiveForwardedHeaders(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<PermissiveForwardedHeadersMarker>();

        builder.Services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure(options =>
            {
                options.ForwardedHeaders =
                    ForwardedHeadersValues.XForwardedFor | ForwardedHeadersValues.XForwardedProto;

                options.KnownProxies.Clear();
#if NET10_0_OR_GREATER
                options.KnownIPNetworks.Clear();
#else
                options.KnownNetworks.Clear();
#endif
            });

        return builder;
    }

    /// <summary>
    /// Применяет forwarded headers с доверием любому узлу сети
    /// </summary>
    /// <remarks>
    /// <para>
    /// Требует предварительного вызова <see cref="AddPermissiveForwardedHeaders"/>:
    /// параметры берутся из DI-контейнера.
    /// </para>
    /// <para>
    /// Вызывайте метод в начале конвейера — до всего, что читает схему или адрес клиента:
    /// <see cref="Routing.PathBaseExtensions.UseConfiguredPathBase"/>,
    /// <see cref="Cors.ConfiguredCorsExtensions.UseConfiguredCorsPolicy"/>, аутентификации,
    /// antiforgery, авторизации и маршрутизации.
    /// </para>
    /// </remarks>
    /// <param name="app">Экземпляр веб-приложения</param>
    /// <returns>Тот же экземпляр <paramref name="app"/> для поддержки цепочки вызовов</returns>
    /// <exception cref="InvalidOperationException">
    /// Выбрасывается, если <see cref="AddPermissiveForwardedHeaders"/> не был вызван.
    /// </exception>
    public static WebApplication UsePermissiveForwardedHeaders(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Services.GetService<PermissiveForwardedHeadersMarker>() is null)
            throw new InvalidOperationException(
                $"Требуется вызов {nameof(AddPermissiveForwardedHeaders)}()");

        var options = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        ((IApplicationBuilder)app).UseForwardedHeaders(options);

        return app;
    }

    private sealed class PermissiveForwardedHeadersMarker;
}
