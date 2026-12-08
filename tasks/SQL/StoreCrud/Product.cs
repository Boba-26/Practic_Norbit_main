namespace StoreCrud;

/// <summary>Товар из таблицы <c>dbo.Products</c> с идентификатором, заданным пользователем.</summary>
/// <param name="Id">Первичный ключ, переданный в CLI.</param>
/// <param name="CategoryId">Ключ существующей категории.</param>
/// <param name="Sku">Уникальный артикул длиной до 32 символов.</param>
/// <param name="Name">Название товара длиной до 100 символов.</param>
/// <param name="Price">Неотрицательная цена в пределах decimal(12, 2).</param>
/// <param name="IsActive">Признак активности товара в каталоге.</param>
internal sealed record Product(int Id, int CategoryId, string Sku, string Name, decimal Price, bool IsActive);

/// <summary>Общий контракт операций с каталогом для ADO.NET и EF Core.</summary>
internal interface IProductStore : IAsyncDisposable
{
    /// <summary>Добавляет товар. Уникальность идентификатора и артикула проверяет база.</summary>
    /// <param name="product">Данные товара с идентификатором.</param>
    /// <param name="cancellationToken">Токен отмены операции с базой.</param>
    /// <returns>Задача, завершающаяся после вставки.</returns>
    Task CreateAsync(Product product, CancellationToken cancellationToken);
    /// <summary>Читает каталог целиком.</summary>
    /// <param name="cancellationToken">Токен отмены операции с базой.</param>
    /// <returns>Товары в порядке возрастания идентификатора.</returns>
    Task<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken);
    /// <summary>Читает один товар по первичному ключу.</summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <param name="cancellationToken">Токен отмены операции с базой.</param>
    /// <returns>Товар или <see langword="null"/>, если строка отсутствует.</returns>
    Task<Product?> ReadAsync(int id, CancellationToken cancellationToken);
    /// <summary>Обновляет данные существующего товара, сохраняя его идентификатор.</summary>
    /// <param name="product">Данные товара с идентификатором.</param>
    /// <param name="cancellationToken">Токен отмены операции с базой.</param>
    /// <returns><see langword="true"/>, если строка найдена и обновлена.</returns>
    Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken);
    /// <summary>Удаляет товар. Ссылки из заказов блокируют удаление на уровне базы.</summary>
    /// <param name="id">Идентификатор товара.</param>
    /// <param name="cancellationToken">Токен отмены операции с базой.</param>
    /// <returns><see langword="true"/>, если строка удалена.</returns>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
