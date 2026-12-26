using Microsoft.AspNetCore.Http;

namespace AndreyAkaSkif.ServiceDefaults.Routing;

/// <summary>
/// Отклоняет запросы, путь которых не начинается с обязательного базового пути
/// </summary>
/// <remarks>
/// Проверяется исходный <see cref="HttpRequest.Path"/>, а не <see cref="HttpRequest.PathBase"/>:
/// последний может быть заполнен раньше другим middleware, например обработкой
/// <c>X-Forwarded-Prefix</c>, и тогда запрос без настроенного префикса прошёл бы дальше
/// </remarks>
internal sealed class RequiredPathBaseMiddleware(RequestDelegate next, PathString pathBase)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments(pathBase))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    }
}
