# Практика НОРБИТ

## Практические задания

В таблице десять практических заданий курса «Разработка на C#» в порядке MyAcademy. Название каждого задания открывает папку с решением.

| № | Задание | Условие в MyAcademy | Что в папке |
| --- | --- | --- | --- |
| 01 | [Типы данных: Задание 1](tasks/DataTypes/CompoundInterest/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5420) | Расчёт сложных процентов по годам. |
| 02 | [Типы данных: Задание 2](tasks/DataTypes/Diamond/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5421) | Построение контура ромба из символов `X`. |
| 03 | [ООП/Задание](tasks/OOP/RectangleDemo/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5432) | Класс прямоугольника, его площадь и периметр. |
| 04 | [Коллекции/Задание](tasks/Collections/SmartStackDemo/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5433) | Обобщённый стек `SmartStack<T>` на массиве. |
| 05 | [Делегаты/Задание](tasks/Delegates/OrderProcessing/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5667) | Расчёт суммы заказа, журналирование и уведомления. |
| 06 | [LINQ/Задание](tasks/LINQ/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5668) | Каталог интернет-магазина, остатки и рейтинг продаж. [Запуск](tasks/LINQ/README.md) |
| 07 | [UNIT-тестирование/Задание](tasks/UNIT-testing/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5669) | Проверка сервиса бронирования с помощью MSTest. [Запуск](tasks/UNIT-testing/README.md) |
| 08 | [Базы данных/Задание](tasks/SQL/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5434) | Схема базы интернет-магазина, запросы и перенос через SSMS. [Инструкция](tasks/SQL/README.md) |
| 09 | [Работа с БД из кода/Задание](tasks/SQL/StoreCrud/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5435) | CRUD товаров через ADO.NET и Entity Framework Core. [Инструкция](tasks/SQL/CRUD.md) |
| 10 | [HTTP/Задание](tasks/HTTP/) | [Открыть](https://myacademy.lanit.ru/webapp/course/662/lesson/5436) | Запросы к Банку России и API сотрудников в Postman. [Коллекция и результаты](tasks/HTTP/README.md) |

### Запуск заданий 01–05

Установите .NET 8 SDK и выполните команду нужного проекта из корня репозитория.

```powershell
dotnet run --project tasks/DataTypes/CompoundInterest
dotnet run --project tasks/DataTypes/Diamond -- 5
dotnet run --project tasks/OOP/RectangleDemo
dotnet run --project tasks/Collections/SmartStackDemo
dotnet run --project tasks/Delegates/OrderProcessing
```

## Финальное задание

Вариант 1 — веб-приложение «Табель» для учёта рабочего времени. Исходный код, инструкция запуска, Swagger и материалы Postman находятся в [репозитории «Табеля»](https://github.com/Boba-26/Norbit-Tabel). [Условие в MyAcademy](https://myacademy.lanit.ru/webapp/course/662/lesson/5364)

## Знакомство с предприятием-партнёром

[Отдельный материал об ООО «НОРБИТ»](partner-overview.md).
