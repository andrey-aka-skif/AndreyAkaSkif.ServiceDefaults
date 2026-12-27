# samples — демонстрационный сервис

Запускаемый Web-API, собранный на пакетах этого репозитория. Нужен, чтобы публичный
API библиотеки можно было проверить руками, а ломающие изменения ловились сборкой,
а не только юнит-тестами.

Пакеты подключены через `ProjectReference` на `src/`: пример всегда собирается против
текущего исходника, опубликованные версии и токен к GitHub Packages не требуются.

## Запуск

Нужен .NET SDK 10: сам пример собирается только под `net10.0`, хотя пакеты
поддерживают и `net9.0`. Из корня репозитория:

```bash
dotnet run --project samples/src/AndreyAkaSkif.ServiceDefaults.Samples.Api
```

Или откройте `samples/AndreyAkaSkif.ServiceDefaults.Samples.slnx` в IDE и запустите
профиль `http` (`http://localhost:5080`) либо `https` (`https://localhost:5081`).
Браузер откроет `/api/swagger`.

## Что посмотреть

| Адрес                             | Что демонстрирует                                                                                                                                           |
| --------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/api`                            | Редирект на Swagger UI (`UseSwaggerUi`)                                                                                                                     |
| `/api/swagger`                    | Swagger UI; вне Production, если не сказано иное                                                                                                             |
| `/api/openapi/v1.json`            | Спецификация из секции `OpenApi`, сгенерированная средствами ASP.NET                                                                                        |
| `/api/health`                     | `MapHealthCheckEndpoint` через базовый путь из `PathBaseAppSettings` (`UseConfiguredPathBase`); в спецификацию точку добавляет `AddHealthCheckEndpointDescription` |
| `/api/versions`                   | `MapVersionsEndpoint` из базового пакета: версия сборки приложения в `server` и пустой `components` — источники компонентов в примере не регистрируются                         |
| `/api/demo/greeting`              | Настройки `DemoAppSettings`, провалидированные на старте хоста и взятые из DI голым типом                                                                   |
| `/api/demo/greeting/Мир`          | Сервис с собственным объектом-параметром `GreetingServiceArgs` вместо объекта секции                                                                        |
| `/api/demo/echo?message=hi`       | Обычный маршрут minimal API                                                                                                                                 |
| `/api/demo/repository`            | Типизированный API-клиент к GitHub (`AddApiClient<GitHubApiClient, GitHubApiClientOptions>`). Единственная точка, которой нужен доступ в интернет           |
| `/api/demo/channel/CurrentA`      | Перечисление как сегмент пути (`AddEnumRouteConstraint<DemoChannel>`). `currenta` и `0` тоже работают и приводятся к `CurrentA`, `999` и `unknown` дают 404 |
| `/api/demo/boom`                  | `ProblemDetails` от `AddExtendedErrorHandling`: в Development с полем `exception`                                                                           |

Базовый путь `/api` обязателен: `PathBaseAppSettings:AllowUnprefixed` равен `false`, поэтому
запросы вне префикса — `/`, `/health`, `/swagger`, `/demo/...` — получают пустой `404`
и до маршрутов не доходят. Значение `AllowUnprefixed: true` вернуло бы прежний режим,
когда приложение отвечает и без префикса.

Логи пишет Serilog (`AddConfiguredLoggingViaSerilog`), конфигурация — секция `Serilog`.
Логи идут в консоль, чтобы пример запускался одной командой и не оставлял после себя
файлов. Ради консоли отдельный пакет не нужен — её умеет и встроенный провайдер; Serilog
подключают, когда логи нужно писать куда-то ещё, см. README пакета.
Политика CORS берётся из секции `CorsPolicy`.

## Как разложен код

```
Program.cs              подключение пакетов библиотеки и конвейер
AppConfiguration/       конфигурация, специфичная для приложения
AppSettings/            объекты секций конфигурации
Endpoints/              конечные точки и типы, которые в них участвуют
Services/               сервисы приложения и их объекты-параметры
Infrastructure/         адаптеры к внешнему миру
```

В `AppConfiguration/` лежат пять методов расширения — по одному на тему, чтобы
`Program.cs` не рос по мере развития приложения:

| Метод                      | Что регистрирует                                                      |
| -------------------------- | --------------------------------------------------------------------- |
| `AddAllAppSettings()`      | объекты настроек, здесь — `DemoAppSettings`                           |
| `AddAppDbContexts()`       | контексты EF Core; в образце выключен, требует запущенного PostgreSQL |
| `AddAppServices()`         | сервисы приложения, здесь — `GreetingService`                         |
| `AddAppHttpClients()`      | типизированные API-клиенты, здесь — `GitHubApiClient`                 |
| `AddAppRouteConstraints()` | ограничения параметров маршрута, здесь — `DemoChannel`                |

### Чем `Infrastructure/` отличается от `Services/`

Граница проходит по смыслу, а не по технике. В `Services/` — логика приложения:
`GreetingService` решает прикладную задачу и ни от чего внешнего не зависит.
В `Infrastructure/` — адаптеры к внешнему миру: `GitHubApiClient` не решает задач
приложения, он переводит чужой REST API на язык типов этого сервиса.

Это каталог, а не слой: образец остаётся образцом библиотеки, полного разделения
на Domain / Application / Infrastructure здесь нет.

Клиент устроен как сгенерированный — интерфейса у него нет, внедряется конкретный класс.
Внутри он знает адрес конечной точки (`repos/{owner}/{name}`), структуру ответа
и требования GitHub: тот отвечает `403` на запрос без `User-Agent`, поэтому заголовок
выставляется в конструкторе клиента, а не в composition root. Наружу тип ответа GitHub
не отдаётся — конечная точка собирает свой, иначе `full_name` и `stargazers_count`
протекли бы в спецификацию образца.

Настройки клиента — `GitHubApiClientOptions` — лежат рядом с клиентом, а не в `AppSettings/`:
там собраны настройки границы приложения, а эти принадлежат адаптеру и достаются ему
как `IOptions<T>`. Имя секции при этом по общему правилу — имя типа настроек.

Вызов `AddApiClient<...>()` — единственный вызов библиотеки, вынесенный из `Program.cs`
в `AppConfiguration/`: он несёт прикладные аргументы-типы и растёт вместе с приложением,
в отличие от `AddConfiguredCorsPolicy()` и соседей.

### Почему объекты настроек лежат в двух разных местах

За словом «настройки» скрываются две роли, и образец показывает обе.

`DemoAppSettings` — **объект секции конфигурации**. Он читается из `appsettings.json`
из одноимённой секции, а правила проверки лежат отдельно, в `DemoAppSettingsValidator`.
Сам тип при этом остаётся чистым POCO: ни интерфейсов, ни атрибутов, ни ссылки на пакет.
Это тип границы приложения, поэтому он лежит в `AppSettings/` и регистрируется через
`AddAppSettings<DemoAppSettings, DemoAppSettingsValidator>()` — в DI попадает значение,
а не `IOptions<T>`.

`GreetingServiceArgs` — **объект-параметр сервиса**. Про конфигурацию он не знает ничего;
он существует ровно затем, чтобы описать, что нужно сервису для работы. Такой тип
принадлежит сервису и лежит рядом с ним, в `Services/`.

Переход между ролями происходит в composition root — в `AddAppServices()`, где значение
из `DemoAppSettings` отображается в `GreetingServiceArgs`. Сам сервис остаётся
независимым от того, как приложение читает настройки. Разницу видно на паре соседних
конечных точек: `/api/demo/greeting` работает с объектом секции, `/api/demo/greeting/{name}` —
с сервисом и его собственным аргументом.

Вызовы пакетов — `AddConfiguredCorsPolicy()`, `AddConfiguredOpenApi()`
и остальные — в `AppConfiguration/` **не** заворачивались и остались в `Program.cs`
на виду. Обёртка сократила бы `Program.cs`, но спрятала бы ровно то, ради чего образец
и существует: чтобы увидеть, как подключается CORS, пришлось бы открывать другой файл.

## Почему адреса в `OpenApi:Servers` относительные

В примере указан только `"/api"` — базовый путь приложения; в строгом режиме корневой
адрес `"/"` недоступен. Абсолютные URL не используются. Swagger UI берёт базовый адрес
запросов из `servers[0]` спецификации, поэтому абсолютный адрес ломает всё, что открыто
не по нему: с профилем `https` (страница на `https://localhost:5081`) запросы ушли бы на
`http://localhost:5080` и браузер отрезал бы их как mixed content — «Failed to fetch»
на каждой конечной точке. То же случилось бы за reverse proxy или на другом хосте.

Адрес с ведущим слешем OpenAPI 3 допускает, он отсчитывается от корня origin: работают
оба профиля, а запрос остаётся same-origin, то есть CORS вообще не участвует. По
спецификации относительный адрес сервера отсчитывается от адреса документа, а не страницы.

Если адресов несколько, Swagger UI берёт базовый из первого элемента списка, поэтому
префикс указывается первым: иначе запросы уходили бы мимо базового пути приложения.

Список необязателен: при пустом или отсутствующем `Servers` пакет подставляет `"/"`.
В примере он задан явно, чтобы был виден и сам параметр, и формат адресов.

## Спецификация как файл в репозитории

Рядом с проектом лежит [openapi/openapi.json](https://github.com/andrey-aka-skif/AndreyAkaSkif.ServiceDefaults/blob/master/samples/src/AndreyAkaSkif.ServiceDefaults.Samples.Api/openapi/openapi.json) —
та же спецификация, что отдаётся по `/api/openapi/v1.json`, но собранная при сборке проекта.
Делает это пакет `Microsoft.Extensions.ApiDescription.Server`; методы библиотеки в сборке
файла не участвуют, они лишь наполняют документ:

```xml
<PropertyGroup>
  <OpenApiDocumentsDirectory>$(MSBuildProjectDirectory)/openapi</OpenApiDocumentsDirectory>
  <OpenApiGenerateDocumentsOptions>--file-name openapi</OpenApiGenerateDocumentsOptions>
</PropertyGroup>
```

Файл коммитится, и CI отдельным шагом сверяет собранный с зафиксированным: изменение
контракта либо видно в диффе PR, либо роняет прогон. По этому же файлу генерируются
клиенты — сервис для этого запускать не нужно.

Обратная сторона: документ собирается запуском приложения в отдельном режиме, поэтому
конфигурация должна быть валидна и на машине сборки — без `OpenApi:Title` упадёт не
сервис, а сборка.

## Показ UI и раздача спецификации управляются раздельно

`OpenApi:Visibility` определяет доступность документа, `Swagger:Visibility` — показ UI.
У обоих ключей три состояния: `ByEnvironment` (умолчание — везде, кроме `Production`),
`Always`, `Never`. В примере ключи не заданы: поведение задаёт среда.

Проверить перебор среды можно переменными окружения:

```bash
ASPNETCORE_ENVIRONMENT=Production OpenApi__Visibility=Always Swagger__Visibility=Always   dotnet run --project samples/src/AndreyAkaSkif.ServiceDefaults.Samples.Api
```

Включить нужно оба: пакеты друг о друге не знают, и с одним лишь `Swagger__Visibility`
страница UI откроется, а документ по своему адресу вернёт `404`.

Там же видно, что заголовок документа и подпись в UI — разные значения. В шапке страницы
Swagger UI стоит `OpenApi:Title` («ServiceDefaults Samples API»): он приходит из самого
документа. В списке документов — `Swagger:Name` («Спецификация примера»): его задаёт
показывающая сторона, и в спецификацию он не попадает. В примере значения намеренно
различаются — совпадающие создают впечатление, что настройка одна.

## Что закомментировано

- **`AndreyAkaSkif.ServiceDefaults.PostgreSQL`** — требует запущенного PostgreSQL, поэтому
  выключен: иначе пример перестал бы запускаться одной командой.

Нужно раскомментировать `ProjectReference` в
[csproj](https://github.com/andrey-aka-skif/AndreyAkaSkif.ServiceDefaults/blob/master/samples/src/AndreyAkaSkif.ServiceDefaults.Samples.Api/AndreyAkaSkif.ServiceDefaults.Samples.Api.csproj),
тело метода и класс `DemoDbContext`
в [AppDbContextsConfigureExtensions.cs](https://github.com/andrey-aka-skif/AndreyAkaSkif.ServiceDefaults/blob/master/samples/src/AndreyAkaSkif.ServiceDefaults.Samples.Api/AppConfiguration/AppDbContextsConfigureExtensions.cs),
плюс секцию `ConnectionStrings` в `appsettings.Development.json`.

Вариант компилируется.

## Solution

У примера свой `samples/AndreyAkaSkif.ServiceDefaults.Samples.slnx`: корневой solution
остаётся только для библиотеки и тестов. В solution примера дополнительно включены все
пять проектов из `src/` — для навигации по исходнику из IDE.

CI собирает `samples/*.slnx` отдельным шагом, поэтому пример не может незаметно
разойтись с библиотекой.
