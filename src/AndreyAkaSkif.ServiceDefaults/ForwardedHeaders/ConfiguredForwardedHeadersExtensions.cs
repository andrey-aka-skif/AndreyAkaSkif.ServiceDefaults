using AndreyAkaSkif.ServiceDefaults.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ForwardedHeadersValues = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders;

namespace AndreyAkaSkif.ServiceDefaults.ForwardedHeaders;

/// <summary>
/// Предоставляет методы расширения для обработки forwarded headers с доверием
/// встроенному allowlist или прокси и сетям из конфигурации
/// </summary>
public static class ConfiguredForwardedHeadersExtensions
{
    /// <summary>
    /// Регистрирует обработку X-Forwarded-For и X-Forwarded-Proto с доверенными прокси
    /// и сетями из конфигурации
    /// </summary>
    /// <remarks>
    /// <para>
    /// Встроенный allowlist сохраняется: по умолчанию доверяется только loopback. Дополнительно
    /// учитывается необязательная секция конфигурации "ForwardedHeadersAppSettings":
    /// <code>
    /// "ForwardedHeadersAppSettings": {
    ///   "KnownProxies": [ "10.0.0.10" ],
    ///   "KnownNetworks": [ "10.0.0.0/8" ]
    /// }
    /// </code>
    /// </para>
    /// <para>
    /// В <c>KnownProxies</c> задаются IP-адреса, в <c>KnownNetworks</c> — сети
    /// в формате CIDR.
    /// Некорректные значения роняют приложение при старте хоста, до первого запроса.
    /// </para>
    /// <para>
    /// Заголовки применяются middleware, который подключается парным методом
    /// <see cref="UseConfiguredForwardedHeaders"/>. Для изолированной сети, где прокси
    /// перезаписывает входящие заголовки и адреса прокси не перечисляются, есть отдельный
    /// разрешительный вариант <see cref="PermissiveForwardedHeadersExtensions.AddPermissiveForwardedHeaders"/>.
    /// </para>
    /// </remarks>
    /// <param name="builder">Построитель приложения</param>
    /// <returns>Тот же экземпляр <paramref name="builder"/> для поддержки цепочки вызовов</returns>
    public static IHostApplicationBuilder AddConfiguredForwardedHeaders(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddValidatedOptions<ForwardedHeadersAppSettings, ForwardedHeadersAppSettingsValidator>();

        builder.Services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ForwardedHeadersAppSettings>>((options, settings) =>
            {
                options.ForwardedHeaders =
                    ForwardedHeadersValues.XForwardedFor | ForwardedHeadersValues.XForwardedProto;

                var value = settings.Value;

                foreach (var proxy in value.KnownProxies ?? [])
                {
                    if (ForwardedHeadersValueParser.TryParseProxy(proxy, out var address))
                        options.KnownProxies.Add(address);
                }

                foreach (var network in value.KnownNetworks ?? [])
                {
                    if (!ForwardedHeadersValueParser.TryParseNetwork(
                            network,
                            out var address,
                            out var prefixLength))
                        continue;

#if NET10_0_OR_GREATER
                    options.KnownIPNetworks.Add(new System.Net.IPNetwork(address, prefixLength));
#else
                    options.KnownNetworks.Add(
                        new Microsoft.AspNetCore.HttpOverrides.IPNetwork(address, prefixLength));
#endif
                }
            });

        return builder;
    }

    /// <summary>
    /// Применяет forwarded headers с доверием встроенному allowlist или конфигурации
    /// </summary>
    /// <remarks>
    /// <para>
    /// Требует предварительного вызова <see cref="AddConfiguredForwardedHeaders"/>:
    /// параметры берутся из DI-контейнера, конфигурация повторно не читается.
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
    /// Выбрасывается, если <see cref="AddConfiguredForwardedHeaders"/> не был вызван.
    /// </exception>
    public static WebApplication UseConfiguredForwardedHeaders(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (app.Services.GetService<IValidateOptions<ForwardedHeadersAppSettings>>() is null)
            throw new InvalidOperationException(
                $"Требуется вызов {nameof(AddConfiguredForwardedHeaders)}()");

        var options = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        ((IApplicationBuilder)app).UseForwardedHeaders(options);

        return app;
    }
}
