using StoreAnalytics.Models;

namespace StoreAnalytics.Data;

/// <summary>Предоставляет воспроизводимые данные для учебных запросов LINQ.</summary>
internal static class TestDataFactory
{
    public const int ElectronicsCategoryId = 1;

    /// <summary>Создаёт справочник с пустой категорией для проверки внешнего соединения.</summary>
    public static Category[] CreateCategories() =>
    [
        new(ElectronicsCategoryId, "Электроника"),
        new(2, "Дом и кухня"),
        new(3, "Книги"),
        new(4, "Спорт"),
        new(5, "Сад и дача")
    ];

    /// <summary>Создаёт справочник для соединения товаров с поставщиками.</summary>
    public static Supplier[] CreateSuppliers() =>
    [
        new(1, "Техносфера", 4.8m),
        new(2, "Электропоставка", 4.6m),
        new(3, "Домашний склад", 4.7m),
        new(4, "Книжная линия", 4.9m),
        new(5, "Спорткомплект", 4.5m),
        new(6, "Садовый сезон", 4.4m)
    ];

    /// <summary>Включает совпадающие цены, нулевые остатки, неактивный товар и товар без поставщика.</summary>
    public static List<Product> CreateProducts()
    {
        var createdAt = new DateTime(2026, 1, 15);

        return
        [
            new(1, "Ноутбук", ElectronicsCategoryId, 1, 119_990m, 4, true, createdAt),
            new(2, "Монитор", ElectronicsCategoryId, 1, 14_990m, 8, true, createdAt),
            // Обе позиции имеют одинаковые имя и цену, но разных поставщиков.
            new(4, "Кабель USB-C", ElectronicsCategoryId, 2, 500m, 12, true, createdAt),
            new(3, "Кабель USB-C", ElectronicsCategoryId, 1, 500m, 5, true, createdAt),
            new(5, "Кабель HDMI", ElectronicsCategoryId, 2, 500m, 6, true, createdAt),
            new(6, "Мышь беспроводная", ElectronicsCategoryId, 1, 1_490m, 0, true, createdAt),
            new(7, "Клавиатура", ElectronicsCategoryId, 2, 2_490m, 3, false, createdAt),
            new(8, "Чайник", 2, 3, 2_190m, 9, true, createdAt),
            new(9, "Контейнер для продуктов", 2, 3, 350m, 13, true, createdAt),
            new(10, "Кружка", 2, null, 299.95m, 2, true, createdAt),
            new(11, "Термос", 2, 3, 1_290m, 7, true, createdAt),
            new(12, "Сковорода", 2, 3, 1_990m, 0, true, createdAt),
            new(13, "Основы C#", 3, 4, 1_490m, 11, true, createdAt),
            new(14, "Алгоритмы", 3, 4, 1_590m, 6, true, createdAt),
            new(15, "Справочник по SQL", 3, 4, 990m, 4, true, createdAt),
            new(16, "Сборник задач", 3, 4, 450m, 8, true, createdAt),
            new(17, "Мяч футбольный", 4, 5, 1_490m, 8, true, createdAt),
            new(18, "Коврик для йоги", 4, 5, 890m, 10, true, createdAt),
            new(19, "Скакалка", 4, 5, 390m, 15, true, createdAt),
            new(20, "Гантель 2 кг", 4, 5, 790m, 5, true, createdAt)
        ];
    }

    /// <summary>Включает разные цены продажи и повтор товара в одном заказе для проверки выручки и подсчёта заказов.</summary>
    public static Order[] CreateOrders() =>
    [
        new(101, 1001, new DateTime(2026, 2, 1),
            [new(1, 1, 114_990m), new(3, 2, 450m), new(3, 1, 500m)]),
        new(102, 1002, new DateTime(2026, 2, 2),
            [new(2, 2, 14_500m), new(4, 2, 500m), new(5, 1, 500m)]),
        new(103, 1003, new DateTime(2026, 2, 2),
            [new(8, 1, 2_090m), new(9, 3, 350m), new(10, 2, 299.95m)]),
        new(104, 1004, new DateTime(2026, 2, 3),
            [new(2, 1, 14_990m), new(3, 1, 500m), new(13, 2, 1_490m)]),
        new(105, 1005, new DateTime(2026, 2, 4),
            [new(17, 3, 1_490m), new(18, 2, 890m), new(20, 2, 790m)]),
        new(106, 1001, new DateTime(2026, 2, 5),
            [new(11, 1, 1_290m), new(14, 1, 1_590m), new(15, 2, 990m)]),
        new(107, 1006, new DateTime(2026, 2, 5),
            [new(8, 2, 2_190m), new(10, 3, 290m), new(12, 1, 1_990m)]),
        new(108, 1007, new DateTime(2026, 2, 6),
            [new(1, 1, 119_990m), new(6, 1, 1_490m), new(17, 1, 1_390m)])
    ];
}
