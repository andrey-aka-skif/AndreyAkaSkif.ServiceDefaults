using AndreyAkaSkif.ServiceDefaults.Settings;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.DataProtection;

/// <summary>
/// Предоставляет методы расширения для настройки Data Protection с постоянным хранением ключей
/// </summary>
public static class ConfiguredDataProtectionExtensions
{
    /// <summary>
    /// Регистрирует Data Protection со стабильным именем приложения и хранением ключей
    /// в каталоге из конфигурации
    /// </summary>
    /// <remarks>
    /// <para>
    /// Имя приложения задаётся параметром <paramref name="applicationName"/> и не зависит
    /// от пути к содержимому приложения: по нему ключи одной и той же программы узнаются
    /// после пересоздания контейнера или переезда на другой стенд.
    /// </para>
    /// <para>
    /// Каталог ключей берётся из необязательной секции конфигурации "DataProtection":
    /// <code>
    /// "DataProtection": {
    ///   "KeysPath": "/var/lib/my-service/keys"
    /// }
    /// </code>
    /// или из переменной окружения <c>DataProtection__KeysPath</c>. Относительный путь
    /// разрешается от корня содержимого приложения. Каталог должен существовать:
    /// библиотека его не создаёт и роняет приложение при старте хоста, если путь не найден.
    /// </para>
    /// <para>
    /// Без <c>KeysPath</c> в среде Development рецепт не вмешивается в штатное хранение ключей
    /// и старт не роняет. Вне Development старт хоста падает: без постоянного каталога сессии
    /// и antiforgery-токены перестают действовать после перезапуска. Для CLI-сценариев, где
    /// Data Protection не используется, требование снимается параметром
    /// <paramref name="requireKeysPath"/> = <c>false</c>.
    /// </para>
    /// </remarks>
    /// <param name="builder">Построитель приложения</param>
    /// <param name="applicationName">Стабильное имя приложения для Data Protection</param>
    /// <param name="requireKeysPath">
    /// Требовать ли заданный <c>DataProtection:KeysPath</c> вне среды Development.
    /// По умолчанию <c>true</c>
    /// </param>
    /// <returns>Тот же экземпляр <paramref name="builder"/> для поддержки цепочки вызовов</returns>
    /// <exception cref="ArgumentException">
    /// Выбрасывается, если <paramref name="applicationName"/> пуст или состоит из пробелов.
    /// </exception>
    public static IHostApplicationBuilder AddConfiguredDataProtectionKeys(
        this IHostApplicationBuilder builder,
        string applicationName,
        bool requireKeysPath = true)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (string.IsNullOrWhiteSpace(applicationName))
            throw new ArgumentException("Не задано имя приложения для Data Protection", nameof(applicationName));

        builder.Services.AddSingleton(new DataProtectionRecipeOptions(requireKeysPath));
        builder.AddValidatedOptions<DataProtectionAppSettings, DataProtectionAppSettingsValidator>(
            DataProtectionDefaults.SectionName);

        builder.Services
            .AddDataProtection()
            .SetApplicationName(applicationName);

        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IConfigureOptions<KeyManagementOptions>, DataProtectionKeyManagementConfigurator>());

        return builder;
    }
}
