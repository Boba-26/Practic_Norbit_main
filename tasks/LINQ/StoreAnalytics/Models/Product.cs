namespace StoreAnalytics.Models;

/// <summary>Товар с текущей ценой, складским остатком и необязательной привязкой к поставщику.</summary>
/// <param name="Id">Ключ товара и критерий сортировки при совпадении цены и названия.</param>
/// <param name="Name">Название товара для поиска и отображения.</param>
/// <param name="CategoryId">Ключ категории в справочнике.</param>
/// <param name="SupplierId">Ключ поставщика или <see langword="null"/>, если поставщик не задан.</param>
/// <param name="Price">Текущая цена единицы без НДС.</param>
/// <param name="StockQuantity">Количество единиц в остатке.</param>
/// <param name="IsActive">Разрешает показ товара в каталоге при положительном остатке.</param>
/// <param name="CreatedAt">Дата добавления товара.</param>
public sealed record Product(
    int Id,
    string Name,
    int CategoryId,
    int? SupplierId,
    decimal Price,
    int StockQuantity,
    bool IsActive,
    DateTime CreatedAt);
