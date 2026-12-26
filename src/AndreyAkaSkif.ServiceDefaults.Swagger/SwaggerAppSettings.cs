namespace AndreyAkaSkif.ServiceDefaults.Swagger;

internal sealed record SwaggerAppSettings
{
    /// <summary>
    /// Имя секции конфигурации
    /// </summary>
    public const string SectionName = "Swagger";

    /// <summary>
    /// Адрес спецификации, используемый при отсутствии значения в конфигурации
    /// </summary>
    /// <remarks>
    /// Относительный адрес от страницы Swagger UI (<c>/swagger/index.html</c>) к документу,
    /// который раздаёт <c>MapOpenApi()</c> при имени документа по умолчанию. Не зависит
    /// от префикса приложения: за reverse proxy с <c>PathBase</c> браузер сам добавит его
    /// к адресу страницы. Пакет не проверяет, кем спецификация сгенерирована, — адрес
    /// может указывать и на сторонний сервис
    /// </remarks>
    public const string DefaultUrl = "../openapi/v1.json";

    public string Url { get; init; } = DefaultUrl;
    public string Name { get; init; } = string.Empty;
    public SwaggerUiVisibility Visibility { get; init; }

    /// <summary>
    /// Имя документа, показываемое в UI
    /// </summary>
    /// <remarks>
    /// Вычисляется, а не подставляется в PostConfigure: свойство только для чтения,
    /// конвейер параметров его не привязывает и умолчание не затирает
    /// </remarks>
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Url : Name;
}
