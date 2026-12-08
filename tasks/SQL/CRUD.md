# CRUD через ADO.NET и Entity Framework Core

Консольная утилита на .NET 8 создаёт, читает, обновляет и удаляет товары в `dbo.Products` базы `NorbitStore` из [задания по SQL](README.md). Ключ `ProductID` задаёт пользователь, как предусмотрено схемой. У товара должна быть существующая категория и уникальный артикул. Товар, на который ссылается позиция заказа, защищён от удаления внешним ключом.

## Подключение и создание базы

Нужны .NET 8 SDK и SQL Server. По умолчанию используется локальный экземпляр `.\SQLEXPRESS` с аутентификацией Windows. Для локального запуска также подходит [SQL Server Express LocalDB](https://learn.microsoft.com/sql/database-engine/configure-windows/sql-server-express-localdb).

1. Проверьте адрес сервера в `ConnectionStrings:NorbitStore` в [StoreCrud/appsettings.json](StoreCrud/appsettings.json). Для LocalDB используйте `Server=(localdb)\\MSSQLLocalDB` в JSON. Для удалённого сервера с доверенным сертификатом задайте `TrustServerCertificate=False`.
2. Из корня репозитория запустите команды:

   ```powershell
   dotnet run --project tasks/SQL/StoreCrud -- init
   dotnet run --project tasks/SQL/StoreCrud -- ado list
   dotnet run --project tasks/SQL/StoreCrud -- ef list
   ```

`init` подключается к `master`, создаёт указанную в конфигурации БД при её отсутствии и выполняет [исходный скрипт схемы и данных](02-schema-and-data.sql) из задания SQL. Появятся пять таблиц и пять демонстрационных товаров. Для создания нужны соответствующие права на сервере и в базе. Повторный запуск в уже инициализированной базе сохраняет текущие данные. Если база была создана по инструкции предыдущего задания, можно сразу выполнять CRUD-команды.

Утилита читает JSON стандартным API `Microsoft.Extensions.Configuration`. При сборке файл копируется рядом со сборкой. Если в строке подключения нужен пароль, задайте полную строку в переменной среды `ConnectionStrings__NorbitStore`, которая имеет приоритет над JSON.

Если при сборке появляется `NU1900` и сборка завершается успешно, NuGet не смог получить сведения об уязвимостях пакетов. Уже собранную утилиту можно запускать командой `dotnet run --project tasks/SQL/StoreCrud --no-build -- ado list`.

## Проверка двух реализаций

В режиме `ado` утилита выполняет параметризованные команды через `SqlConnection` и `SqlCommand` и читает результаты через `SqlDataReader`. В режиме `ef` она использует `DbContext`, LINQ, `SaveChangesAsync`, `ExecuteUpdateAsync` и `ExecuteDeleteAsync`. Набор команд одинаковый в обоих режимах.

В примере обе реализации читают изменения друг друга. Для демонстрации выбран свободный ID 101 и существующие категории 1 и 2.

```powershell
dotnet run --project tasks/SQL/StoreCrud -- ado create 101 1 DEMO-101 "Подставка для ноутбука" 1290.00 true
dotnet run --project tasks/SQL/StoreCrud -- ef get 101
dotnet run --project tasks/SQL/StoreCrud -- ef update 101 2 DEMO-101 "Подставка складная" 1190.50 false
dotnet run --project tasks/SQL/StoreCrud -- ado get 101
dotnet run --project tasks/SQL/StoreCrud -- ado delete 101

dotnet run --project tasks/SQL/StoreCrud -- ef create 101 1 DEMO-101 "Подставка для ноутбука" 1290.00 true
dotnet run --project tasks/SQL/StoreCrud -- ado update 101 1 DEMO-101 "Подставка складная" 1190.50 false
dotnet run --project tasks/SQL/StoreCrud -- ef get 101
dotnet run --project tasks/SQL/StoreCrud -- ef delete 101
```

Формат команд доступен через `--help`. Обновление заменяет все поля товара, кроме ID. Коды завершения приведены в таблице.

| Код | Результат |
| ---: | --- |
| 0 | Команда выполнена |
| 1 | Ошибка SQL Server |
| 2 | Ошибка аргументов или конфигурации |
| 3 | Товар не найден |
| 130 | Операция отменена через Ctrl+C |
