namespace StoreCrud;

internal sealed record Product(int Id, int CategoryId, string Sku, string Name, decimal Price, bool IsActive);

internal interface IProductStore : IAsyncDisposable
{
    Task CreateAsync(Product product, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken);
    Task<Product?> ReadAsync(int id, CancellationToken cancellationToken);
    Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken);
}
