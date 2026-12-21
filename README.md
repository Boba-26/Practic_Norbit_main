# Практика Норбит

Учебные задания по практике. У каждого задания своя папка с исходным кодом и инструкцией по запуску.

## Задания

| № | Задание | Описание |
| --- | --- | --- |
| 01 | [Аналитика интернет-магазина](tasks/LINQ/) | Консольное приложение на C# с каталогом, отчётом по остаткам и рейтингом продаж на LINQ. |
| 02 | [BookingService Unit Tests](tasks/UNIT-testing/) | Сервис бронирования и изолированные тесты на MSTest. |
| 03 | [Работа с реляционной БД](tasks/SQL/) | База интернет-магазина на SQL Server, запросы и перенос базы через SSMS. |
| 04 | [CRUD через ADO.NET и Entity Framework Core](tasks/SQL/CRUD.md) | Консольная утилита для каталога `NorbitStore` с двумя реализациями доступа к данным. |
| 05 | [HTTP-запросы в Postman](tasks/HTTP/) | Курсы Банка России, создание и получение списка сотрудников, скриншоты запросов и ответов. |
| 06 | [Сложные проценты](tasks/DataTypes/CompoundInterest/) | Сумма накоплений по годам с точностью до копеек. |
| 07 | [Ромб](tasks/DataTypes/Diamond/) | Контур из символов `X` с нечётными диагоналями и пустым центром. |
| 08 | [ООП — прямоугольник](tasks/OOP/RectangleDemo/) | Координаты, размеры, периметр и площадь. |
| 09 | [Коллекции — умный стек](tasks/Collections/SmartStackDemo/) | `SmartStack<T>` на массиве с обходом от вершины к основанию. |
| 10 | [Делегаты — обработка заказа](tasks/Delegates/OrderProcessing/) | Фильтрация позиций, расчёт цены, журнал и событие завершения. |

### Запуск заданий 06–10

Установите .NET 8 SDK и выполните нужную команду из корня репозитория.

```powershell
dotnet run --project tasks/DataTypes/CompoundInterest
dotnet run --project tasks/DataTypes/Diamond -- 5
dotnet run --project tasks/OOP/RectangleDemo
dotnet run --project tasks/Collections/SmartStackDemo
dotnet run --project tasks/Delegates/OrderProcessing
```

В примере обработки заказа первый расчёт показывает, что после сбоя одного подписчика следующий получает уведомление. Перед повторным расчётом эти два обработчика отписываются.
