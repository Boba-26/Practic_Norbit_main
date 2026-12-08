using Microsoft.EntityFrameworkCore;

namespace StoreCrud;

internal sealed class StoreDbContext(DbContextOptions<StoreDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();
        product.ToTable("Products", "dbo");
        product.HasKey(p => p.Id);
        product.Property(p => p.Id).HasColumnName("ProductID").ValueGeneratedNever();
        product.Property(p => p.CategoryId).HasColumnName("CategoryID");
        product.Property(p => p.Sku).HasColumnName("SKU").HasMaxLength(32);
        product.Property(p => p.Name).HasMaxLength(100);
        product.Property(p => p.Price).HasPrecision(12, 2);
        product.HasIndex(p => p.Sku).IsUnique().HasDatabaseName("UX_Products_SKU");
    }
}

internal sealed class EfProductStore(string connectionString) : IProductStore
{
    private readonly StoreDbContext db = new(new DbContextOptionsBuilder<StoreDbContext>()
        .UseSqlServer(connectionString)
        .Options);

    public async Task CreateAsync(Product product, CancellationToken cancellationToken)
    {
        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken) =>
        await db.Products.AsNoTracking().OrderBy(p => p.Id).ToListAsync(cancellationToken);

    public Task<Product?> ReadAsync(int id, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken) =>
        await db.Products.Where(p => p.Id == product.Id).ExecuteUpdateAsync(setters => setters
            .SetProperty(p => p.CategoryId, product.CategoryId)
            .SetProperty(p => p.Sku, product.Sku)
            .SetProperty(p => p.Name, product.Name)
            .SetProperty(p => p.Price, product.Price)
            .SetProperty(p => p.IsActive, product.IsActive), cancellationToken) == 1;

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken) =>
        await db.Products.Where(p => p.Id == id).ExecuteDeleteAsync(cancellationToken) == 1;

    public ValueTask DisposeAsync() => db.DisposeAsync();
}
