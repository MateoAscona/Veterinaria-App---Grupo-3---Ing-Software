using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Infrastructure.Persistence;

namespace VeterinaryApp.Infrastructure.Products;

public sealed class ProductRepository(VeterinaryDbContext dbContext) : IProductRepository
{
    public async Task<IReadOnlyList<Product>> SearchAsync(string? term, bool lowStockOnly = false, CancellationToken cancellationToken = default)
    {
        var query = BuildAggregateQuery(dbContext.Products.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(product =>
                product.Description.Contains(normalized)
                || (product.ProductType != null && product.ProductType.Description.Contains(normalized))
                || (product.Supplier != null && product.Supplier.Name.Contains(normalized)));
        }

        if (lowStockOnly)
        {
            query = query.Where(product => product.CurrentStock <= product.MinimumStock);
        }

        return await query
            .OrderBy(product => product.Description)
            .ThenBy(product => product.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        BuildAggregateQuery(dbContext.Products.AsNoTracking())
            .SingleOrDefaultAsync(product => product.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await BuildAggregateQuery(dbContext.Products.AsNoTracking())
            .Where(product => ids.Contains(product.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProductType>> ListTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var query = dbContext.ProductTypes.AsNoTracking();
        if (activeOnly)
        {
            query = query.Where(type => type.IsActive);
        }

        return await query.OrderBy(type => type.Description).ToListAsync(cancellationToken);
    }

    public Task<ProductType?> GetTypeByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.ProductTypes.SingleOrDefaultAsync(type => type.Id == id, cancellationToken);

    public Task<ProductType?> GetActiveTypeByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default)
    {
        var normalized = description.Trim();
        return dbContext.ProductTypes.AsNoTracking()
            .SingleOrDefaultAsync(type => type.IsActive
                && type.Description == normalized
                && (!excludingId.HasValue || type.Id != excludingId.Value), cancellationToken);
    }

    public async Task<IReadOnlyList<Supplier>> ListSuppliersAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var query = dbContext.Suppliers.AsNoTracking();
        if (activeOnly)
        {
            query = query.Where(supplier => supplier.IsActive);
        }

        return await query.OrderBy(supplier => supplier.Name).ToListAsync(cancellationToken);
    }

    public Task<Supplier?> GetSupplierByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Suppliers.SingleOrDefaultAsync(supplier => supplier.Id == id, cancellationToken);

    public Task<Supplier?> GetActiveSupplierByNameAsync(string name, int? excludingId = null, CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim();
        return dbContext.Suppliers.AsNoTracking()
            .SingleOrDefaultAsync(supplier => supplier.IsActive
                && supplier.Name == normalized
                && (!excludingId.HasValue || supplier.Id != excludingId.Value), cancellationToken);
    }

    public async Task SaveProductAsync(Product product, CancellationToken cancellationToken = default)
    {
        if (product.Id == 0)
        {
            dbContext.Products.Add(product);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var persisted = await dbContext.Products.SingleOrDefaultAsync(current => current.Id == product.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Product {product.Id} was not found.");

        persisted.Description = product.Description;
        persisted.ProductTypeId = product.ProductTypeId;
        persisted.SupplierId = product.SupplierId;
        persisted.CostPrice = product.CostPrice;
        persisted.SalePrice = product.SalePrice;
        persisted.CurrentStock = product.CurrentStock;
        persisted.MinimumStock = product.MinimumStock;
        persisted.IsActive = product.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveTypeAsync(ProductType type, CancellationToken cancellationToken = default)
    {
        if (type.Id == 0)
        {
            dbContext.ProductTypes.Add(type);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var persisted = await dbContext.ProductTypes.SingleOrDefaultAsync(current => current.Id == type.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Product type {type.Id} was not found.");

        persisted.Description = type.Description;
        persisted.IsActive = type.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveSupplierAsync(Supplier supplier, CancellationToken cancellationToken = default)
    {
        if (supplier.Id == 0)
        {
            dbContext.Suppliers.Add(supplier);
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var persisted = await dbContext.Suppliers.SingleOrDefaultAsync(current => current.Id == supplier.Id, cancellationToken)
            ?? throw new InvalidOperationException($"Supplier {supplier.Id} was not found.");

        persisted.Name = supplier.Name;
        persisted.Phone = supplier.Phone;
        persisted.Email = supplier.Email;
        persisted.Address = supplier.Address;
        persisted.IsActive = supplier.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static IQueryable<Product> BuildAggregateQuery(IQueryable<Product> query) =>
        query
            .Include(product => product.ProductType)
            .Include(product => product.Supplier);
}
