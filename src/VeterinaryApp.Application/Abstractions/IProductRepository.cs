using VeterinaryApp.Domain.Products;

namespace VeterinaryApp.Application.Abstractions;

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> SearchAsync(string? term, bool lowStockOnly = false, CancellationToken cancellationToken = default);
    Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProductType>> ListTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<ProductType?> GetTypeByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ProductType?> GetActiveTypeByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Supplier>> ListSuppliersAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
    Task<Supplier?> GetSupplierByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<Supplier?> GetActiveSupplierByNameAsync(string name, int? excludingId = null, CancellationToken cancellationToken = default);
    Task SaveProductAsync(Product product, CancellationToken cancellationToken = default);
    Task SaveTypeAsync(ProductType type, CancellationToken cancellationToken = default);
    Task SaveSupplierAsync(Supplier supplier, CancellationToken cancellationToken = default);
}
