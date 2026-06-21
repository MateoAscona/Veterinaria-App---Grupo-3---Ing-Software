using VeterinaryApp.Application;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Sales;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Clients;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Domain.Sales;

namespace VeterinaryApp.Application.Tests;

public sealed class SaleServiceTests
{
    [Fact]
    public async Task SaveAsync_CreatesSaleWithGroupedLinesAndPriceSnapshots()
    {
        var client = CreateClient(7, "Ada Lovelace");
        var bandage = CreateProduct(15, "Bandage", salePrice: 12.50m, currentStock: 10);
        var syringe = CreateProduct(16, "Syringe", salePrice: 7.25m, currentStock: 6);
        var repository = new InMemorySaleRepository([]);
        var service = CreateService("Receptionist", repository, new InMemoryClientRepository([client]), new InMemoryProductRepository([bandage, syringe]));

        var result = await service.SaveAsync(new SaveSaleRequest(
            client.Id,
            new DateTime(2026, 6, 18, 14, 0, 0),
            [new(bandage.Id, 2), new(bandage.Id, 3), new(syringe.Id, 1)]));

        Assert.True(result.Succeeded);
        var saved = Assert.Single(repository.Items);
        Assert.Equal(client.Id, saved.ClientId);
        Assert.Equal(69.75m, saved.TotalAmount);
        Assert.Equal(-5, repository.LastStockDeltas[bandage.Id]);
        Assert.Equal(-1, repository.LastStockDeltas[syringe.Id]);

        Assert.Collection(
            saved.Lines.OrderBy(line => line.ProductId),
            line =>
            {
                Assert.Equal(bandage.Id, line.ProductId);
                Assert.Equal(5, line.Quantity);
                Assert.Equal(12.50m, line.UnitPrice);
                Assert.Equal(62.50m, line.LineTotal);
            },
            line =>
            {
                Assert.Equal(syringe.Id, line.ProductId);
                Assert.Equal(1, line.Quantity);
                Assert.Equal(7.25m, line.UnitPrice);
                Assert.Equal(7.25m, line.LineTotal);
            });
    }

    [Fact]
    public async Task SaveAsync_RejectsMissingClient()
    {
        var service = CreateService(
            "Admin",
            new InMemorySaleRepository([]),
            new InMemoryClientRepository([CreateClient(7, "Ada Lovelace")]),
            new InMemoryProductRepository([CreateProduct(15, "Bandage", 12.50m, 10)]));

        var result = await service.SaveAsync(new SaveSaleRequest(0, new DateTime(2026, 6, 18, 14, 0, 0), [new(15, 1)]));

        Assert.False(result.Succeeded);
        Assert.Contains("cliente válido", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SaveAsync_RejectsMissingLines()
    {
        var client = CreateClient(7, "Ada Lovelace");
        var repository = new InMemorySaleRepository([]);
        var service = CreateService(
            "Admin",
            repository,
            new InMemoryClientRepository([client]),
            new InMemoryProductRepository([CreateProduct(15, "Bandage", 12.50m, 10)]));

        var result = await service.SaveAsync(new SaveSaleRequest(client.Id, new DateTime(2026, 6, 18, 14, 0, 0), []));

        Assert.False(result.Succeeded);
        Assert.Contains("al menos un producto", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Items);
    }

    [Fact]
    public async Task SaveAsync_RejectsInsufficientStock()
    {
        var client = CreateClient(7, "Ada Lovelace");
        var product = CreateProduct(15, "Bandage", salePrice: 12.50m, currentStock: 2);
        var repository = new InMemorySaleRepository([]);
        var service = CreateService("Receptionist", repository, new InMemoryClientRepository([client]), new InMemoryProductRepository([product]));

        var result = await service.SaveAsync(new SaveSaleRequest(client.Id, new DateTime(2026, 6, 18, 14, 0, 0), [new(product.Id, 3)]));

        Assert.False(result.Succeeded);
        Assert.Contains("stock suficiente", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(repository.Items);
    }

    [Theory]
    [InlineData("Veterinarian")]
    [InlineData("ReadOnly")]
    public async Task MutationAsync_BlocksUnauthorizedRoles(string role)
    {
        var client = CreateClient(7, "Ada Lovelace");
        var product = CreateProduct(15, "Bandage", salePrice: 12.50m, currentStock: 10);
        var repository = new InMemorySaleRepository([
            CreateSale(1, client, true, [CreateSaleLine(product, quantity: 2, unitPrice: 12.50m)])
        ]);
        var service = CreateService(role, repository, new InMemoryClientRepository([client]), new InMemoryProductRepository([product]));

        var saveResult = await service.SaveAsync(new SaveSaleRequest(client.Id, new DateTime(2026, 6, 18, 14, 0, 0), [new(product.Id, 1)]));
        var deleteResult = await service.DeleteAsync(1);

        Assert.False(saveResult.Succeeded);
        Assert.Contains("no puede guardar ventas", saveResult.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(deleteResult.Succeeded);
        Assert.Contains("no puede eliminar ventas", deleteResult.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, repository.SoftDeleteCallCount);
    }

    [Fact]
    public async Task GetAsync_PreservesHistoricalPricesAfterCatalogChange()
    {
        var client = CreateClient(7, "Ada Lovelace");
        var savedProduct = CreateProduct(15, "Bandage", salePrice: 20m, currentStock: 10);
        var savedSale = CreateSale(3, client, true, [CreateSaleLine(savedProduct, quantity: 2, unitPrice: 12.50m)]);
        var service = CreateService(
            "Receptionist",
            new InMemorySaleRepository([savedSale]),
            new InMemoryClientRepository([client]),
            new InMemoryProductRepository([savedProduct]));

        var details = await service.GetAsync(savedSale.Id);

        Assert.NotNull(details);
        var line = Assert.Single(details!.Lines);
        Assert.Equal(12.50m, line.UnitPrice);
        Assert.Equal(25m, line.LineTotal);
        Assert.Equal(25m, details.TotalAmount);
    }

    [Fact]
    public async Task DeleteAsync_RestoresStockExactlyOnce()
    {
        var client = CreateClient(7, "Ada Lovelace");
        var product = CreateProduct(15, "Bandage", salePrice: 12.50m, currentStock: 10);
        var repository = new InMemorySaleRepository([
            CreateSale(5, client, true, [CreateSaleLine(product, quantity: 3, unitPrice: 12.50m)])
        ]);
        var service = CreateService("Admin", repository, new InMemoryClientRepository([client]), new InMemoryProductRepository([product]));

        var firstDelete = await service.DeleteAsync(5);
        var secondDelete = await service.DeleteAsync(5);

        Assert.True(firstDelete.Succeeded);
        Assert.True(secondDelete.Succeeded);
        Assert.Equal(1, repository.SoftDeleteCallCount);
        Assert.False(repository.Items.Single().IsActive);
        Assert.Equal(3, repository.LastRestoredStockDeltas[product.Id]);
    }

    private static SaleService CreateService(
        string role,
        ISaleRepository sales,
        IClientRepository clients,
        IProductRepository products) =>
        new(sales, clients, products, SignedIn(role), new PermissionService());

    private static Client CreateClient(int id, string fullName) =>
        new() { Id = id, FullName = fullName, IsActive = true };

    private static Product CreateProduct(int id, string description, decimal salePrice, int currentStock, bool isActive = true) =>
        new()
        {
            Id = id,
            Description = description,
            ProductTypeId = 1,
            SupplierId = 1,
            CostPrice = 5m,
            SalePrice = salePrice,
            CurrentStock = currentStock,
            MinimumStock = 1,
            IsActive = isActive
        };

    private static Sale CreateSale(int id, Client client, bool isActive, IReadOnlyList<SaleLine> lines)
    {
        var sale = new Sale
        {
            Id = id,
            ClientId = client.Id,
            Client = client,
            SoldAt = new DateTime(2026, 6, 18, 14, 0, 0),
            IsActive = isActive
        };

        sale.ReplaceLines(lines);
        return sale;
    }

    private static SaleLine CreateSaleLine(Product product, int quantity, decimal unitPrice) =>
        new()
        {
            ProductId = product.Id,
            Product = product,
            Quantity = quantity,
            UnitPrice = unitPrice
        };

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

    private sealed class InMemorySaleRepository(List<Sale> seedSales) : ISaleRepository
    {
        public List<Sale> Items { get; } = seedSales;
        public IReadOnlyDictionary<int, int> LastStockDeltas { get; private set; } = new Dictionary<int, int>();
        public IReadOnlyDictionary<int, int> LastRestoredStockDeltas { get; private set; } = new Dictionary<int, int>();
        public int SoftDeleteCallCount { get; private set; }

        public Task<IReadOnlyList<Sale>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = Items.Where(sale =>
                    string.IsNullOrWhiteSpace(term)
                    || (sale.Client?.FullName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();

            return Task.FromResult<IReadOnlyList<Sale>>(result);
        }

        public Task<Sale?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(sale => sale.Id == id));

        public Task SaveAsync(
            Sale sale,
            IReadOnlyList<SaleLine> lines,
            IReadOnlyDictionary<int, int> stockDeltas,
            CancellationToken cancellationToken = default)
        {
            sale.ReplaceLines(lines);
            LastStockDeltas = stockDeltas.ToDictionary();

            var existing = Items.SingleOrDefault(current => current.Id == sale.Id);
            if (existing is null)
            {
                sale.Id = sale.Id == 0 ? (Items.Count == 0 ? 1 : Items.Max(current => current.Id) + 1) : sale.Id;
                foreach (var line in sale.Lines)
                {
                    line.SaleId = sale.Id;
                }

                Items.Add(sale);
                return Task.CompletedTask;
            }

            existing.ClientId = sale.ClientId;
            existing.Client = sale.Client;
            existing.SoldAt = sale.SoldAt;
            existing.IsActive = sale.IsActive;
            existing.ReplaceLines(lines);
            return Task.CompletedTask;
        }

        public Task SoftDeleteAsync(int saleId, CancellationToken cancellationToken = default)
        {
            SoftDeleteCallCount++;
            var sale = Items.Single(current => current.Id == saleId);
            sale.IsActive = false;
            LastRestoredStockDeltas = sale.Lines
                .GroupBy(line => line.ProductId)
                .ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryClientRepository(List<Client> clients) : IClientRepository
    {
        public Task<IReadOnlyList<Client>> SearchAsync(string? term, CancellationToken cancellationToken = default)
        {
            var result = clients.Where(client => string.IsNullOrWhiteSpace(term) || client.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            return Task.FromResult<IReadOnlyList<Client>>(result);
        }

        public Task<Client?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(clients.SingleOrDefault(client => client.Id == id));

        public Task SaveAsync(Client client, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryProductRepository(List<Product> products) : IProductRepository
    {
        public Task<IReadOnlyList<Product>> SearchAsync(string? term, bool lowStockOnly = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Product>>(products);

        public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(products.SingleOrDefault(product => product.Id == id));

        public Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Product>>(products.Where(product => ids.Contains(product.Id)).ToList());

        public Task<IReadOnlyList<ProductType>> ListTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<ProductType>>([]);
        public Task<ProductType?> GetTypeByIdAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult<ProductType?>(null);
        public Task<ProductType?> GetActiveTypeByDescriptionAsync(string description, int? excludingId = null, CancellationToken cancellationToken = default) => Task.FromResult<ProductType?>(null);
        public Task<IReadOnlyList<Supplier>> ListSuppliersAsync(bool activeOnly = true, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Supplier>>([]);
        public Task<Supplier?> GetSupplierByIdAsync(int id, CancellationToken cancellationToken = default) => Task.FromResult<Supplier?>(null);
        public Task<Supplier?> GetActiveSupplierByNameAsync(string name, int? excludingId = null, CancellationToken cancellationToken = default) => Task.FromResult<Supplier?>(null);
        public Task SaveProductAsync(Product product, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveTypeAsync(ProductType type, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveSupplierAsync(Supplier supplier, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
