using Microsoft.EntityFrameworkCore;

namespace StoreCrud;

/// <summary>Сопоставляет модель каталога с существующей схемой SQL Server.</summary>
internal sealed class StoreDbContext(DbContextOptions<StoreDbContext> options) : DbContext(options)
{
    /// <summary>Набор товаров, сопоставленный с таблицей dbo.Products.</summary>
    public DbSet<Product> Products => Set<Product>();

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();
        product.ToTable("Products", "dbo");
        product.HasKey(p => p.Id);
        // Первичный ключ задаётся в команде create и хранится в столбце без IDENTITY.
        product.Property(p => p.Id).HasColumnName("ProductID").ValueGeneratedNever();
        product.Property(p => p.CategoryId).HasColumnName("CategoryID");
        product.Property(p => p.Sku).HasColumnName("SKU").HasMaxLength(32);
        product.Property(p => p.Name).HasMaxLength(100);
        product.Property(p => p.Price).HasPrecision(12, 2);
        product.HasIndex(p => p.Sku).IsUnique().HasDatabaseName("UX_Products_SKU");
    }
}

/// <summary>Выполняет операции каталога через EF Core.</summary>
internal sealed class EfProductStore(string connectionString) : IProductStore
{
    private readonly StoreDbContext db = new(new DbContextOptionsBuilder<StoreDbContext>()
        .UseSqlServer(connectionString)
        .Options);

    /// <inheritdoc/>
    public async Task CreateAsync(Product product, CancellationToken cancellationToken)
    {
        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken) =>
        await db.Products.AsNoTracking().OrderBy(p => p.Id).ToListAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<Product?> ReadAsync(int id, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    /// <inheritdoc/>
    /// <remarks>Записывает изменения одной командой SQL без предварительного чтения товара.</remarks>
    public async Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken) =>
        await db.Products.Where(p => p.Id == product.Id).ExecuteUpdateAsync(setters => setters
            .SetProperty(p => p.CategoryId, product.CategoryId)
            .SetProperty(p => p.Sku, product.Sku)
            .SetProperty(p => p.Name, product.Name)
            .SetProperty(p => p.Price, product.Price)
            .SetProperty(p => p.IsActive, product.IsActive), cancellationToken) == 1;

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        await db.Products.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => db.DisposeAsync();
}
