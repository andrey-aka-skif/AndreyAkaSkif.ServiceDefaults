# Журнал изменений

Формат основан на [Keep a Changelog](https://keepachangelog.com/ru/1.1.0/).
Этот проект придерживается [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Журнал ведётся с версии 0.0.46. Заметки к более ранним выпускам —
в [Releases](https://github.com/andrey-aka-skif/AndreyAkaSkif.ServiceDefaults/releases).

## [0.0.53] - 2026-12-28

Выпуск добавляет сводку версий компонентов: базовый пакет отдаёт конечную точку `/versions`, а `.PostgreSQL` поставляет версию сервера и последние применённые миграции по схемам. Изменения только добавляют публичный API.

### Добавлено

- `AddVersionsEndpoint()` / `MapVersionsEndpoint()` — анонимная конечная точка `GET /versions` относительно базового пути: версия сборки приложения в `server` и сведения зарегистрированных в DI источников `IVersionComponentSource` в `components`; опрос параллельный, с таймаутом по умолчанию 3 с и настройкой через `VersionsEndpointOptions`; недоступный компонент получает `null`, ответ остаётся `200`
- `.PostgreSQL`: `PostgreSqlDatabaseVersionReader.GetAsync()` — версия сервера PostgreSQL и последняя применённая миграция по каждой схеме контекстов одной базы; схема берётся из конфигурации контекста, модели или `current_schema()`, отсутствие таблицы истории даёт `null` для схемы

## [0.0.52] - 2026-12-27

Выпуск добавляет рецепты для работы за reverse proxy: обработку forwarded headers с явным выбором доверия к прокси и сохранение ключей Data Protection в каталог из конфигурации. Изменения только добавляют публичный API.

### Добавлено

- `AddConfiguredForwardedHeaders()` / `UseConfiguredForwardedHeaders()` — обработка `X-Forwarded-For` и `X-Forwarded-Proto` с доверием встроенному allowlist, прокси и сетям из секции `ForwardedHeadersAppSettings`
- `AddPermissiveForwardedHeaders()` / `UsePermissiveForwardedHeaders()` — разрешительный вариант для изолированной сети: очищает встроенный allowlist и принимает forwarded headers от любого узла
- `AddConfiguredDataProtectionKeys()` — Data Protection со стабильным именем приложения и хранением ключей в каталоге из `DataProtection:KeysPath` или `DataProtection__KeysPath`; вне Development без заданного каталога приложение не стартует, требование отключается параметром `requireKeysPath`

## [0.0.51] - 2026-12-27

Выпуск делает базовый путь обязательным для запросов и исправляет адреса документации за префиксом. Изменения поведения `PathBase` ломающие: потребителям нужно проверить конфигурацию и вызовы.

### Добавлено

- `PathBaseAppSettings:AllowUnprefixed` — возвращает прежнее поведение, когда приложение отвечает и без базового пути; по умолчанию `false`

### Изменено

- **Ломающее.** `PathBaseAppSettings:Path` обязателен и не может быть пустым или `/`; отсутствие секции или недопустимое значение роняют приложение при старте
- **Ломающее.** По умолчанию `UseConfiguredPathBase` отклоняет запросы без базового пути пустым `404`: до маршрутов они не доходят. Режим глобален для конвейера — SPA и статика вне префикса в том же процессе тоже получают `404`; `AllowUnprefixed: true` возвращает доступ по исходным адресам
- `Swagger:Url` по умолчанию — `../openapi/v1.json` относительно страницы UI: адрес работает и напрямую, и за reverse proxy с префиксом
- `Microsoft.Extensions.Hosting.Abstractions` обновлён с 10.0.12 до 10.0.14 — зависимость пакета `AndreyAkaSkif.ServiceDefaults.PostgreSQL`

### Исправлено

- перенаправление с корня на Swagger UI учитывает `PathBase`
- в документации исправлены описания резолвинга адресов `OpenApi:Servers` и `Swagger:Url`, а также учёта `PathBase` генератором OpenAPI
- в примере `OpenApi:Servers` начинается с `/api`, а `launchSettings` открывает `/api/swagger`

## [0.0.50] - 2026-09-12

Технический выпуск. Для потребителя меняется только зависимость пакета `AndreyAkaSkif.ServiceDefaults.PostgreSQL`.

### Изменено

- `Microsoft.Extensions.Hosting.Abstractions` обновлён с 10.0.11 до 10.0.12 — зависимость пакета `AndreyAkaSkif.ServiceDefaults.PostgreSQL`, остальных пакетов обновление не касается

## [0.0.49] - 2026-09-09

Выпуск снимает жёсткую привязку контекста PostgreSQL к имени строки подключения
`DefaultConnection`. Прежние вызовы работают без правок.

### Добавлено

- `AddSimplePostgreSQLContext<T>`: необязательный параметр `connectionName` — имя
  строки подключения в разделе `ConnectionStrings`, по умолчанию `DefaultConnection`

### Изменено

- `AddSimplePostgreSQLContext<T>` проверяет аргументы: `null` в `builder` и пустое
  `connectionName` отвергаются при регистрации

## [0.0.48] - 2026-08-30

Выпуск переводит спецификацию на встроенную генерацию и разводит пакеты по ролям:
`.OpenApi` документ генерирует, `.Swagger` только показывает. Изменения ломающие —
потребителю потребуется поправить конфигурацию и вызовы.

### Изменено

- **Ломающее.** Спецификация генерируется встроенными средствами ASP.NET. Роли пакетов
  разведены: `.OpenApi` генерирует документ, `.Swagger` только показывает его в UI.
  Генератор Swashbuckle из библиотеки убран.
- **Ломающее.** Адрес спецификации при использовании `.Swagger` изменён с
  `/swagger/{ApiVersion}/swagger.json` на `/openapi/{DocumentName}.json`. Клиентам,
  которые генерируются по спецификации, адрес нужно поправить.
- **Ломающее.** Секция `SwaggerAppSettings` разделена на две: `OpenApi` описывает документ
  (`Title`, `Description`, `DocumentName`, `Version`, `Servers`), `Swagger` — показ
  (`Url`, `Name`).
- **Ломающее.** `ApiVersion` стал `OpenApi:Version` и означает версию контракта API —
  произвольную строку, а не `System.Version`: прежняя проверка отвергала любое значение
  с предрелизным суффиксом. Имя документа от версии отвязано и задаётся `DocumentName`,
  поэтому адрес спецификации при выпусках больше не меняется.
- **Ломающее.** Методы `.Swagger` заменены одной парой `AddSwaggerUi` / `UseSwaggerUi`:
  прежние `AddDefaultOpenApiViaSwagger` / `UseDefaultOpenApiViaSwagger` и
  `AddConfiguredOpenApiViaSwagger` / `UseConfiguredOpenApiViaSwagger` удалены. Деление на
  «по умолчанию» и «из конфигурации» потеряло смысл: обязательных ключей у секции нет.
- **Ломающее.** Описание конечной точки `/health` переехало в `.OpenApi`:
  `AddHealthCheckEndpointSwagger` и `AddHealthCheckEndpointWithSwagger` заменены на
  `AddHealthCheckEndpointDescription`, публичный тип `HealthChecksDocumentFilter` удалён.
  Сервисы проверки по-прежнему включает `AddHealthCheckEndpoint` из базового пакета.
- **Ломающее.** У `.Swagger` осталась единственная зависимость —
  `Swashbuckle.AspNetCore.SwaggerUI`. Ссылки на базовый пакет у него больше нет: кто
  получал `AndreyAkaSkif.ServiceDefaults` транзитивно, должен добавить его явно.
- **Ломающее.** `Swashbuckle.AspNetCore.Annotations` не поставляется: `[SwaggerOperation]`
  и `EnableAnnotations()` не работают. Описания операций задаются средствами фреймворка —
  `[EndpointSummary]`, `[EndpointDescription]`, `.WithSummary()`.
- **Ломающее.** Имена схем строит встроенный генератор, и для обобщённых типов они
  отличаются от прежних: клиенты по спецификации перегенерируются.
- На `net10.0` схема перечисления состоит из одного списка `enum`, без явного
  `type: string`: тип следует из значений — так документ пишет встроенный генератор
  в OpenAPI 3.1. Состав значений прежний.
- Доступность документа и показ UI управляются ключами `OpenApi:Visibility` и
  `Swagger:Visibility` с тремя значениями: `ByEnvironment` (умолчание), `Always`, `Never`.
  Прежде и документ, и UI существовали только в Development; теперь они доступны в любой
  среде, кроме Production, а в Production включаются ключом. Ключи независимы: в Production
  включать нужно оба.
- `Description` документа стал необязательным.

### Добавлено

- `.OpenApi`: пара `AddConfiguredOpenApi` / `UseConfiguredOpenApi` — атрибуция документа
  из секции `OpenApi`, и `AddHealthCheckEndpointDescription` — описание конечной точки
  проверки жизнеспособности с адресом-параметром
- в примере сервиса спецификация собирается в файл при сборке проекта
  (`Microsoft.Extensions.ApiDescription.Server`) и коммитится в репозиторий; CI сверяет
  собранную с зафиксированной

## [0.0.47] - 2026-08-30

Технический выпуск. Для потребителя пакетов изменений нет: публичный API, целевые
фреймворки и зависимости самих пакетов прежние.

### Изменено

- `Microsoft.NET.Test.Sdk` обновлён с 18.8.1 до 18.9.0 — зависимость тестового проекта,
  в поставку пакетов она не входит
- адрес реестра Gitea в воркфлоу публикации вынесен в переменные репозитория

## [0.0.46] - 2026-08-13

Технический выпуск. Публичный API и целевые фреймворки не менялись; из
изменений, доходящих до потребителя пакетов, — только патч одной зависимости.

### Изменено

- `Microsoft.Extensions.Hosting.Abstractions` обновлён с 10.0.10 до 10.0.11 —
  зависимость пакета `AndreyAkaSkif.ServiceDefaults.PostgreSQL`, остальных
  пакетов обновление не касается
- воркфлоу приведены к общему стандарту CI/CD: публикация переименована в
  `publish.yml` и переведена на встроенный `GITHUB_TOKEN`, разбор релизного тега
  вынесен в общий композитный экшен `.ci/actions/prepare-nuget-release`
- в CI добавлены проверка упаковки (`dotnet pack`) и сборка документации

### Добавлено

- зеркальный набор воркфлоу для внутреннего инстанса Gitea (`.gitea/workflows`)
- `CONTRIBUTING.md`: устройство репозитория, порядок выпуска, токены обоих
  реестров
