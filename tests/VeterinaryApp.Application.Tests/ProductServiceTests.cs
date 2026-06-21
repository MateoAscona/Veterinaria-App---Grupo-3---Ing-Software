using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Products;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Products;

namespace VeterinaryApp.Application.Tests;

public sealed class ProductServiceTests
{
    [Fact]
    public async Task SaveProductAsync_AdminWithValidRequest_PersistsProduct()
    {
        var repository = SeededRepository();
        var service = CreateService(repository, "Admin");

        var result = await service.SaveProductAsync(new SaveProductRequest(null, "Vaccine", 1, 1, 10, 15, 8, 2, true));

        Assert.True(result.Succeeded);
        var saved = Assert.Single(await repository.SearchAsync("Vaccine", false));
        Assert.Equal(1, saved.ProductTypeId);
        Assert.Equal(1, saved.SupplierId);
    }

    [Fact]
    public async Task SaveProductAsync_ReadOnlyUser_DeniesMutation()
    {
        var service = CreateService(SeededRepository(), "ReadOnly");

        var result = await service.SaveProductAsync(new SaveProductRequest(null, "Vaccine", 1, 1, 10, 15, 8, 2, true));

        Assert.False(result.Succeeded);
        Assert.Contains("no puede guardar", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveProductAsync_InactiveOrMissingLookups_ReturnsValidationError()
    {
        var repository = SeededRepository();
        var service = CreateService(repository, "Admin");

        var missingType = await service.SaveProductAsync(new SaveProductRequest(null, "Vaccine", 99, 1, 10, 15, 8, 2, true));
        var inactiveSupplier = await service.SaveProductAsync(new SaveProductRequest(null, "Vaccine", 1, 2, 10, 15, 8, 2, true));

        Assert.False(missingType.Succeeded);
        Assert.Contains("tipo", missingType.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(inactiveSupplier.Succeeded);
        Assert.Contains("proveedor", inactiveSupplier.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveTypeAndSupplierAsync_DuplicateActiveNames_ReturnValidationErrors()
    {
        var repository = SeededRepository();
        var service = CreateService(repository, "Admin");

        var duplicateType = await service.SaveProductTypeAsync(new SaveProductTypeRequest(null, "Medicine", true));
        var duplicateSupplier = await service.SaveSupplierAsync(new SaveSupplierRequest(null, "Vet Supplies", null, null, null, true));

        Assert.False(duplicateType.Succeeded);
        Assert.Contains("duplic", duplicateType.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(duplicateSupplier.Succeeded);
        Assert.Contains("duplic", duplicateSupplier.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchAsync_LowStockOnly_ReturnsLowStockSummaries()
    {
        var repository = SeededRepository();
        repository.Products.Add(new Product { Id = 20, Description = "Low", ProductTypeId = 1, ProductType = repository.Types[0], SupplierId = 1, Supplier = repository.Suppliers[0], CurrentStock = 2, MinimumStock = 2, IsActive = true });
        repository.Products.Add(new Product { Id = 21, Description = "Healthy", ProductTypeId = 1, ProductType = repository.Types[0], SupplierId = 1, Supplier = repository.Suppliers[0], CurrentStock = 5, MinimumStock = 2, IsActive = true });
        var service = CreateService(repository, "ReadOnly");

        var result = await service.SearchAsync(null, lowStockOnly: true);

        var summary = Assert.Single(result);
        Assert.Equal("Low", summary.Description);
        Assert.True(summary.IsLowStock);
    }

    [Fact]
    public async Task ListSuppliersAsync_ReturnsEnrichedLookupDataForEditHydration()
    {
        var repository = SeededRepository();
        var service = CreateService(repository, "ReadOnly");

        var suppliers = await service.ListSuppliersAsync(activeOnly: false);

        var supplier = Assert.Single(suppliers, item => item.Id == 1);
        Assert.Equal("Vet Supplies", supplier.Name);
        Assert.Equal("555-0101", supplier.Phone);
        Assert.Equal("contact@vetsupplies.test", supplier.Email);
        Assert.Equal("Main St 123", supplier.Address);
        Assert.True(supplier.IsActive);
    }

    private static ProductService CreateService(InMemoryProductRepository repository, string role) =>
        new(repository, SignedIn(role), new PermissionService());

    private static InMemoryProductRepository SeededRepository() =>
        new(
            [new ProductType { Id = 1, Description = "Medicine", IsActive = true }, new ProductType { Id = 2, Description = "Inactive", IsActive = false }],
            [new Supplier { Id = 1, Name = "Vet Supplies", Phone = "555-0101", Email = "contact@vetsupplies.test", Address = "Main St 123", IsActive = true }, new Supplier { Id = 2, Name = "Inactive Supplier", Phone = "555-0199", Email = "inactive@test.local", Address = "Old Rd 45", IsActive = false }]);

    private static ICurrentSession SignedIn(string role)
    {
        var session = new TestSession();
        session.SignIn(new CurrentUser(1, "user", "Test User", role));
        return session;
    }

    private sealed class TestSession : ICurrentSession
    {
        public CurrentUser? User { get; private set; }
        public bool IsAuthenticated => User is not null;
        public void SignIn(CurrentUser user) => User = user;
        public void SignOut() => User = null;
    }

    private sealed class InMemoryProductRepository(List<ProductType> types, List<Supplier> suppliers) : IProductRepository
    {
        public List<Product> Products { get; } = [];
        public List<ProductType> Types { get; } = types;
        public List<Supplier> Suppliers { get; } = suppliers;

        public Task<IReadOnlyList<Product>> SearchAsync(string? term, bool lowStockOnly = false, CancellationToken cancellationToken = default)
        {
            var query = Products.Where(product => !lowStockOnly || product.CurrentStock <= product.MinimumStock);
            if (!string.IsNullOrWhiteSpace(term))
            {
                query = query.Where(product => product.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (product.ProductType?.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (product.Supplier?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            return Task.FromResult<IReadOnlyList<Product>>(query.ToList());
        }

        public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Products.SingleOrDefault(product => product.Id == id));

        public Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Product>>(Products.Where(product => ids.Contains(product.Id)).ToList());

        public Task<IReadOnlyList<ProductType>> ListTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductType>>(Types.Where(type => !activeOnly || type.IsActive).ToList());

        public Task<ProductType?> GetTypeByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Types.SingleOrDefault(type => type.Id == id));

        public Task<ProductType?> GetActiveTypeByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Types.SingleOrDefault(type => type.IsActive && type.Description.Equals(description, StringComparison.OrdinalIgnoreCase) && type.Id != excludingId));

        public Task<IReadOnlyList<Supplier>> ListSuppliersAsync(bool activeOnly = true, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Supplier>>(Suppliers.Where(supplier => !activeOnly || supplier.IsActive).ToList());

        public Task<Supplier?> GetSupplierByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Suppliers.SingleOrDefault(supplier => supplier.Id == id));

        public Task<Supplier?> GetActiveSupplierByNameAsync(string name, int? excludingId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Suppliers.SingleOrDefault(supplier => supplier.IsActive && supplier.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && supplier.Id != excludingId));

        public Task SaveProductAsync(Product product, CancellationToken cancellationToken = default)
        {
            if (product.Id == 0)
            {
                product.Id = Products.Count == 0 ? 1 : Products.Max(existing => existing.Id) + 1;
                Products.Add(product);
            }
            return Task.CompletedTask;
        }

        public Task SaveTypeAsync(ProductType type, CancellationToken cancellationToken = default)
        {
            if (type.Id == 0)
            {
                type.Id = Types.Max(existing => existing.Id) + 1;
                Types.Add(type);
            }
            return Task.CompletedTask;
        }

        public Task SaveSupplierAsync(Supplier supplier, CancellationToken cancellationToken = default)
        {
            if (supplier.Id == 0)
            {
                supplier.Id = Suppliers.Max(existing => existing.Id) + 1;
                Suppliers.Add(supplier);
            }
            return Task.CompletedTask;
        }
    }
}
