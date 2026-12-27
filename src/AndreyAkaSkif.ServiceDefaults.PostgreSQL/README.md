# Service Defaults simple PostgreSQL Context

Регистрация контекста Entity Framework Core с провайдером PostgreSQL одним вызовом и чтение версии сервера с последними применёнными миграциями.

Пакет самостоятельный: зависимости от `AndreyAkaSkif.ServiceDefaults` у него нет,
он может использоваться отдельно.

## Установка

```sh
dotnet add package AndreyAkaSkif.ServiceDefaults.PostgreSQL
```

Поддерживаются `net9.0` и `net10.0`. На `net9.0` подтягивается
`Npgsql.EntityFrameworkCore.PostgreSQL` 9.x (и, соответственно, EF Core 9),
на `net10.0` — 10.x.

## Возможности
- `AddSimplePostgreSQLContext<T>(connectionName)` — регистрация контекста, производного
  от `DbContext`, через стандартный `AddDbContext<T>()` с провайдером Npgsql и строкой
  подключения из конфигурации. Имя строки подключения необязательно и по умолчанию
  равно `DefaultConnection`.
- `PostgreSqlDatabaseVersionReader.GetAsync(contexts, cancellationToken)` — версия сервера PostgreSQL и последняя применённая миграция по каждой схеме для набора контекстов одной базы.

## Пример
```csharp
var builder = WebApplication.CreateBuilder(args);

builder.AddSimplePostgreSQLContext<AppContext>();

var app = builder.Build();

app.Run();
```

## Конфигурация
Строка подключения берётся из раздела `ConnectionStrings`. По умолчанию читается имя
`DefaultConnection` — соглашение шаблонов .NET:

```json
"ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=mydb;Username=user;Password=pass"
}
```

Имя строки подключения — конвенция приложения, а не пакета. Если строки подключения
названы по контексту, имя передаётся параметром, и переименовывать строку подключения
в `appsettings`, в переменных окружения развёртывания и в конфигурации миграций
не требуется:

```csharp
builder.AddSimplePostgreSQLContext<CatalogContext>("Catalog");
builder.AddSimplePostgreSQLContext<ReportingContext>("Reporting");
```

```json
"ConnectionStrings": {
    "Catalog": "Host=localhost;Database=catalog;Username=user;Password=pass",
    "Reporting": "Host=localhost;Database=reporting;Username=user;Password=pass"
}
```

Пустое имя отвергается с `ArgumentException` при регистрации: иначе строка подключения
молча оказалась бы пустой, и ошибка всплыла бы только при первом обращении к базе.

## Версия сервера и миграции
```csharp
var database = await PostgreSqlDatabaseVersionReader.GetAsync(
    [journalContext, identityContext],
    cancellationToken);
```

`PostgreSqlDatabaseVersion` содержит:

- `FullVersion` — значение `current_setting('server_version')` как есть, например `18.7 (Debian 18.7-1.pgdg13+1)`;
- `Version` — версия выпуска по тем же правилам, что и в `/versions`: первое слово полной строки без суффикса после `-` и части после `+`, для примера выше это `18.7`;
- `Migrations` — словарь «схема → последний `MigrationId`». Значение `null` означает, что таблицы истории миграций в схеме нет (`42P01`) или в ней нет записей.

Версия сервера читается один раз на вызов через соединение первого контекста. Для каждого контекста схема таблицы истории миграций выбирается по приоритету: `MigrationsHistoryTableSchema` из конфигурации контекста, иначе схема модели по умолчанию (`HasDefaultSchema`), иначе `current_schema()` сервера. Имя таблицы берётся из конфигурации контекста, по умолчанию — `__EFMigrationsHistory`; из неё читается наибольший `MigrationId`. Несколько контекстов одной базы дают словарь, в котором по записи на каждую схему.

Прочие ошибки базы — недоступность, нехватка прав, разорванное соединение — пробрасываются вызывающему; отмена токеном даёт `OperationCanceledException`. Пустая коллекция контекстов и `null` в ней отвергаются с `ArgumentException`. В композиции с конечной точкой `/versions` исключение обрабатывает источник приложения: он превращает недоступность базы в `null` компонента и предупреждение в журнал.

## Особенности
### Логирование чувствительных данных
`EnableSensitiveDataLogging` включается автоматически и **только в среде Development**.
В остальных средах SQL-запросы с параметрами в логи не попадают.

### Что метод не делает
Пакет только регистрирует контекст. Миграции, `EnsureCreated()` и проверка доступности
базы данных остаются за приложением. Проверку БД, если она нужна, следует добавлять
отдельной конечной точкой Health Checks, а не в `/health` из пакета
`AndreyAkaSkif.ServiceDefaults`.

## Документация
Подробности и примеры:
https://github.com/andrey-aka-skif/AndreyAkaSkif.ServiceDefaults

## Сообщить о проблеме
https://github.com/andrey-aka-skif/AndreyAkaSkif.ServiceDefaults/issues
