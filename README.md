# DentalLocal

![Логотип DentalLocal](src/DentalLocal.Client/wwwroot/logo.jpg)

Локальная информационная система для стоматологической клиники. Текущая рабочая копия содержит реестр пациентов, карточку с одонтограммой, календарь визитов, планы лечения, платежи и долги, склад материалов, отчёты и резервное копирование базы PostgreSQL.

**Статус:** разработка V2.0. Готовность к медицинской эксплуатации, полноценное восстановление вложений и офлайн-установка на чистой Windows-машине пока не подтверждены. Подтверждённые проблемы и результаты проверок: [журнал аудита](docs/audit/PROJECT_AUDIT.md).

![Экран входа DentalLocal](docs/screenshots/login.png)

## Устройство проекта

| Каталог | Назначение |
|---|---|
| `src/DentalLocal.Domain` | Сущности и бизнес-правила |
| `src/DentalLocal.Application` | Команды, запросы, валидация и прикладные сценарии |
| `src/DentalLocal.Persistence` | EF Core, PostgreSQL, миграции и репозитории |
| `src/DentalLocal.Infrastructure` | Бэкапы, PDF, Excel, фоновые службы и запуск PostgreSQL |
| `src/DentalLocal.Server` | Локальный ASP.NET Core Minimal API |
| `src/DentalLocal.Client` | Blazor WebAssembly и MudBlazor |
| `src/DentalLocal.Shared` | Общие API-контракты |
| `src/DentalLocal.Launcher` | WPF-приложение запуска для Windows |
| `tests` | Модульные и интеграционные тесты |
| `installer` | Скрипты публикации и Inno Setup |

Стек: .NET 10, Blazor WebAssembly, ASP.NET Core, EF Core/Npgsql, PostgreSQL, MediatR, MudBlazor, QuestPDF, ClosedXML, WPF и Inno Setup. Модели зубов находятся локально в `src/DentalLocal.Client/wwwroot/models`; генератор исходной геометрии — `tools/teeth-model-generator`.

## Требования для разработки

- Windows с .NET SDK 10.
- PostgreSQL: проект умеет запускать портативный дистрибутив из `Database/pgsql`. Нужна корректная строка `ConnectionStrings:Default`.
- Docker — только для интеграционных тестов Testcontainers.
- Inno Setup 6+ — только для сборки установщика.

## Запуск исходного кода

Из корня репозитория в двух терминалах:

```powershell
dotnet restore DentalLocal.slnx
dotnet run --project src/DentalLocal.Server --launch-profile http
```

```powershell
dotnet run --project src/DentalLocal.Client --launch-profile http
```

Клиент разработки открывается по `http://localhost:5171`, сервер — по `http://localhost:5005`. Проверка готовности сервера: `http://localhost:5005/health/ready`. Для установленной сборки клиент публикуется в `wwwroot` сервера и открывается через Launcher.

В `src/DentalLocal.Server/appsettings.json` содержится пример строки подключения с `Password=CHANGE_ME`. Реальный пароль следует задавать вне исходного кода. Исходный общий код доступа в сидере — `111111`; его следует сменить при первой настройке. Рабочие пароли и PIN не публикуйте в репозитории.

## Сборка и тесты

```powershell
dotnet build DentalLocal.slnx
dotnet test DentalLocal.slnx
powershell -File installer/build.ps1
```

Тесты с базой поднимают изолированную PostgreSQL через Testcontainers и не должны запускаться на рабочей базе клиники. На 01.12.2026 прошли Domain 64, Application 72 и шесть тест-кейсов политики пути резервной копии; шесть тестов с базой не смогли стартовать из-за недоступного Docker endpoint. Сборка Debug прошла с предупреждениями о зависимостях; детали приведены в журнале аудита.

Для выпуска установщика добавьте портативный PostgreSQL в `Database/pgsql`, затем выполните `installer/build.ps1` и соберите `installer/DentalLocal.iss` через `ISCC`. Подробности: [installer/README.md](installer/README.md). Наличие скрипта само по себе не подтверждает работоспособность установщика на чистой машине.

## Данные и резервные копии

База хранится в PostgreSQL; вложения пациентов — в `Data/Files`. Сервис резервного копирования сейчас создаёт зашифрованный дамп базы, **без вложений**. Поэтому нельзя считать одну копию `.backup` полным архивом данных клиники. До внедрения и проверки общего механизма сохранения необходимо отдельно сохранять и проверять `Data/Files`.

## Интерфейс

Поддерживаются русский, таджикский и английский языки, светлая и тёмная тема. Карточка пациента содержит 2D-одонтограмму; 3D-модель загружается локально при включённой настройке. Скриншот входа снят с работающего клиента без медицинских данных. Полное браузерное и визуальное тестирование V2.0 ещё не выполнено; изображения клинических экранов будут добавлены после проверки на вымышленных данных.

## Документы

- [ТЗ V1.0 по текущему коду](docs/TZ_DentalLocal_Current.md)
- [Журнал аудита и приоритеты V2.0](docs/audit/PROJECT_AUDIT.md)
- [Фактически применённые навыки](docs/audit/SKILLS_USAGE.md)

Лицензия в репозитории пока не определена. Для клинических правил, сроков хранения и матрицы доступа требуется согласование с клиникой и применимыми требованиями юрисдикции.
