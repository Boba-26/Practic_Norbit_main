# Табель — учёт рабочего времени

Итоговое задание по практике Норбит, вариант 1. Сотрудник списывает часы на задачи проектов компании и видит свой журнал за день, месяц или всё время. Для выбранного дня жёлтый стикер показывает результат ниже 8 часов, зелёный — ровно 8, красный — выше 8.

## Запуск

Нужны .NET SDK 8, Node.js 20 или 22 и npm. Команды для PowerShell из корня репозитория:

```powershell
Set-Location tasks/TimeTracker/web
npm.cmd ci
npm.cmd run build
Set-Location ..
dotnet run --project src/TimeTracker.Api
```

- [Веб-интерфейс](http://localhost:5180/)
- [Swagger UI](http://localhost:5180/swagger/index.html)
- [OpenAPI JSON](http://localhost:5180/swagger/v1/swagger.json)
- [Проверка готовности сервера](http://localhost:5180/health)

Зарегистрируйте сотрудника, затем создайте проект, активную задачу и проводку. API можно запустить отдельно командой `dotnet run --project src/TimeTracker.Api`. При первом старте миграция создаёт `src/TimeTracker.Api/timetracker.db`.

## API

Базовый путь — `/api/v1`. Запросы к справочникам и журналу требуют сессии. POST на `/sessions` устанавливает cookie. Swagger UI и интерфейс используют cookie браузера. В Postman оставьте включённым cookie jar.

| Маршрут | Операции |
| --- | --- |
| `/employees` | POST — регистрация |
| `/sessions` | POST — вход |
| `/sessions/current` | GET — текущий сотрудник, DELETE — выход |
| `/projects`, `/projects/{id}` | GET, POST, PUT, DELETE |
| `/tasks`, `/tasks/{id}` | GET, POST, PUT, DELETE |
| `/time-entries`, `/time-entries/{id}` | GET, POST, PUT, DELETE |

Примеры фильтра журнала: `/time-entries`, `/time-entries?date=2026-12-08` и `/time-entries?month=2026-12`. Дата и месяц задаются по отдельности. `page` и `pageSize` управляют выдачей строк. Поле `totalHours` содержит сумму за весь выбранный период. Поле `day` заполняется при фильтрации по дате.

У каждого сотрудника свой лимит 24 часа на календарный день. Для повторного списания на ту же задачу создаётся отдельная проводка. Зависимые записи защищены внешними ключами. Если проект или задача используются, API возвращает `409 Conflict` при удалении. Сотрудники работают с общими справочниками. Трудозатраты доступны только их автору. Точность списания — 0,01 часа.

## Postman

Импортируйте [коллекцию](postman/TimeTracker.postman_collection.json) и запустите 25 запросов в указанном порядке. Регистрация автоматически подставляет новый тестовый логин и код проекта. Коллекция проверяет создание записей, фильтры, дневные статусы и ожидаемые ответы `409`. Для скриншотов при повторном прогоне используйте отдельную тестовую базу.

| Сценарий | Скриншот Postman |
| --- | --- |
| Вход сотрудника | [200 OK](postman/screenshots/01-session-200.jpg) |
| Итог дня ровно 8 часов | [200 OK](postman/screenshots/02-day-summary-200.jpg) |
| Попытка превысить 24 часа | [409 Conflict](postman/screenshots/03-daily-limit-409.jpg) |
| Создание проводки | [201 Created](postman/screenshots/04-entry-created-201.jpg) |

## Автоматическая проверка

Запустите API с отдельной базой в одном терминале:

```powershell
$env:ConnectionStrings__TimeTracker = 'Data Source=timetracker-test.db;Foreign Keys=True'
dotnet run --project src/TimeTracker.Api
```

Во втором терминале из `tasks/TimeTracker`:

```powershell
dotnet run --project tests/TimeTracker.Acceptance
```

C#-сценарий обращается к настоящему API и SQLite. Он проверяет CRUD, валидацию, права доступа, суточные и месячные итоги, границы 8 и 24 часа, деактивацию задач, конкурентное списание и документацию Swagger.

## Контейнер и развёртывание

Команды выполняются из корня репозитория.

```powershell
docker build -f tasks/TimeTracker/Dockerfile -t norbit-timetracker .
docker run --rm -p 5180:8080 -e Security__RequireHttps=false -v timetracker-data:/app/data norbit-timetracker
```

Для публичной демонстрации Render создайте Web Service из этого репозитория, выберите Docker, оставьте корень репозитория как контекст сборки и задайте путь `tasks/TimeTracker/Dockerfile`. Health check — `/health`. Флаг `Security__RequireHttps=false` предназначен для локального HTTP. На HTTPS сохраняйте значение по умолчанию. [Бесплатный Render Web Service](https://render.com/docs/free) хранит локальный файл SQLite до остановки или пересоздания экземпляра. Для долговременного хранения нужен постоянный том в `/app/data`.

[Описание программы и логической структуры](docs/Описание-программы.md)
