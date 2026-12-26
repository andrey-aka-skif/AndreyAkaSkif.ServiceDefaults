using AndreyAkaSkif.ServiceDefaults.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AndreyAkaSkif.ServiceDefaults.Routing;

/// <summary>
/// Предоставляет методы расширения для регистрации middleware, добавляющего базовый путь
/// в DI-контейнере
/// </summary>
public static class PathBaseExtensions
{
    /// <summary>
    /// Регистрирует настройки базового пути
    /// </summary>
    /// <remarks>
    /// <para>
    /// Требует обязательную секцию конфигурации "PathBaseAppSettings" следующего вида:
    /// <code>
    /// "PathBaseAppSettings": {
    ///   "Path": "/api",
    ///   "AllowUnprefixed": false
    /// }
    /// </code>
    /// Без секции или с пустым значением <see cref="PathBaseAppSettings.Path"/> приложение
    /// не стартует.
    /// </para>
    /// <para>
    /// По умолчанию (<see cref="PathBaseAppSettings.AllowUnprefixed"/> = <c>false</c>)
    /// запросы без базового пути получают 404. Значение <c>true</c> возвращает прежнее
    /// поведение: приложение отвечает и по исходным адресам, и под префиксом.
    /// </para>
    /// <para>
    /// Допустимый формат <see cref="PathBaseAppSettings.Path"/> — путь
    /// вида "/segment[/segment...]", где сегмент состоит из unreserved-символов RFC 3986:
    /// <code>
    /// A-Za-z0-9 - . _ ~
    /// </code>
    /// Хвостовой слеш допустим — <c>UsePathBase</c> срезает его сам.
    /// </para>
    /// <para>
    /// Percent-encoding не поддерживается: базовый путь сравнивается с уже раскодированным
    /// путём запроса, поэтому "%D0%B0" останется буквальными символами. Не-ASCII символы
    /// также запрещены — базовый путь попадает в спецификацию OpenApi, в конфигурацию
    /// обратного прокси и в логи, где становится источником двойного кодирования.
    /// </para>
    /// <para>
    /// Некорректное значение роняет приложение при старте хоста, до первого запроса.
    /// Подключение в конвейер — <see cref="UseConfiguredPathBase"/>.
    /// </para>
    /// </remarks>
    /// <param name="builder">Построитель приложения</param>
    /// <returns>Тот же экземпляр <paramref name="builder"/> для поддержки цепочки вызовов</returns>
    public static IHostApplicationBuilder AddConfiguredPathBase(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddValidatedOptions<PathBaseAppSettings, PathBaseAppSettingsValidator>();

        return builder;
    }

    /// <summary>
    /// Добавляет базовый путь на основе конфигурации
    /// </summary>
    /// <remarks>
    /// <para>
    /// Требует предварительного вызова <see cref="AddConfiguredPathBase"/>:
    /// настройки берутся из DI-контейнера, конфигурация повторно не читается.
    /// </para>
    /// <para>
    /// <strong>Важно:</strong>
    /// <list type="bullet">
    /// <item>По умолчанию запросы без базового пути получают пустой 404 и до маршрутов
    /// не доходят</item>
    /// <item>При <see cref="PathBaseAppSettings.AllowUnprefixed"/> = <c>true</c> доступны
    /// и основной путь, и путь с префиксом</item>
    /// <item>Проверка глобальна для конвейера: если приложение отдаёт вне префикса SPA,
    /// статику или другие маршруты, под строгим режимом они тоже получат 404</item>
    /// </list>
    /// </para>
    /// <para>
    /// Метод должен вызываться после обработки ошибок и до всего, что маршрутизирует или
    /// проверяет запрос: OpenApi, Swagger UI, CORS, аутентификации, авторизации, antiforgery
    /// и маршрутизации. Иначе запрос без префикса успеет получить ответ от более раннего
    /// middleware. Проверяется исходный путь до <c>UsePathBase</c>, поэтому заранее
    /// заполненный <c>PathBase</c> (например, из <c>X-Forwarded-Prefix</c>) не пропускает
    /// запрос без настроенного префикса.
    /// </para>
    /// <para>
    /// Генератор спецификации OpenApi учитывает базовый путь в адресе сервера, но пакет
    /// <c>AndreyAkaSkif.ServiceDefaults.OpenApi</c> с настроенной секцией заменяет серверы
    /// своим списком. Чтобы Swagger UI отправлял запросы под префиксом, укажите его первым
    /// в секции конфигурации:
    /// <code>
    /// "OpenApi": {
    ///     "Servers": [ "/api" ]
    /// }
    /// </code>
    /// </para>
    /// </remarks>
    /// <param name="app">Экземпляр веб-приложения</param>
    /// <returns>Тот же экземпляр <paramref name="app"/> для поддержки цепочки вызовов</returns>
    /// <exception cref="InvalidOperationException">
    /// Выбрасывается, если <see cref="AddConfiguredPathBase"/> не был вызван.
    /// </exception>
    public static WebApplication UseConfiguredPathBase(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // без парного Add* конвейер отдал бы пустой путь и саброутинг молча
        // перестал бы работать, поэтому наличие правил валидации проверяется явно
        if (app.Services.GetService<IValidateOptions<PathBaseAppSettings>>() is null)
            throw new InvalidOperationException(
                $"Требуется вызов {nameof(AddConfiguredPathBase)}()");

        var settings = app.Services.GetRequiredService<IOptions<PathBaseAppSettings>>().Value;
        ((IApplicationBuilder)app).UseConfiguredPathBase(settings);

        return app;
    }
}

/// <summary>
/// Подключает middleware базового пути к произвольному построителю конвейера
/// </summary>
internal static class PathBasePipelineExtensions
{
    internal static IApplicationBuilder UseConfiguredPathBase(
        this IApplicationBuilder app,
        PathBaseAppSettings settings)
    {
        if (!settings.AllowUnprefixed)
            app.UseMiddleware<RequiredPathBaseMiddleware>(
                new PathString(settings.Path.TrimEnd('/')));

        app.UsePathBase(settings.Path);

        return app;
    }
}
