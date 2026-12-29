using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MvcJsonOptions = Microsoft.AspNetCore.Mvc.JsonOptions;

namespace AndreyAkaSkif.ServiceDefaults.Json;

/// <summary>
/// Предоставляет методы расширения для строгой обработки чисел в JSON
/// </summary>
public static class StrictJsonNumbersExtensions
{
    /// <summary>
    /// Запрещает чтение и запись чисел строками в JSON для минимальных API, контроллеров и генератора OpenAPI
    /// </summary>
    /// <param name="builder">Строитель приложения</param>
    /// <remarks>
    /// <para>
    /// По умолчанию <c>JsonSerializerDefaults.Web</c> включает
    /// <see cref="JsonNumberHandling.AllowReadingFromString"/>: сервис принимает <c>"5"</c>
    /// вместо <c>5</c>, а встроенный генератор спецификации OpenAPI в .NET 10 отражает это
    /// объединением типов <c>["integer", "string"]</c> (или <c>["number", "string"]</c>)
    /// с регулярным выражением в <c>pattern</c>. Генераторы клиентов отображают такое
    /// объединение в нетипизированный <c>any</c> или <c>object</c>.
    /// </para>
    /// <para>
    /// Настраиваются оба набора параметров сериализации: <c>Microsoft.AspNetCore.Http.Json</c>
    /// для минимальных API и генератора спецификации OpenAPI и
    /// <c>Microsoft.AspNetCore.Mvc.Json</c> для контроллеров. Если задать только первый,
    /// спецификация пообещает строгость, которой у контроллеров нет; если только второй —
    /// контроллер вернёт <c>400</c> на строку, которую спецификация продолжает разрешать.
    /// </para>
    /// <para>
    /// Метод вызывается явно и не входит в настройки по умолчанию: отказ принимать числа
    /// в кавычках меняет поведение существующих конечных точек.
    /// </para>
    /// </remarks>
    /// <returns>Тот же экземпляр <paramref name="builder"/> для поддержки цепочки вызовов</returns>
    public static IHostApplicationBuilder AddStrictJsonNumbers(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

        builder.Services.Configure<MvcJsonOptions>(options =>
            options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict);

        return builder;
    }
}
