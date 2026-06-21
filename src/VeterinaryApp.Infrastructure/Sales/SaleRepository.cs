using Microsoft.EntityFrameworkCore;
using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Domain.Sales;
using VeterinaryApp.Infrastructure.Persistence;

namespace VeterinaryApp.Infrastructure.Sales;

public sealed class SaleRepository(VeterinaryDbContext dbContext) : ISaleRepository
{
    public async Task<IReadOnlyList<Sale>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var query = BuildAggregateQuery(dbContext.Sales.AsNoTracking());

        if (!string.IsNullOrWhiteSpace(term))
        {
            var normalized = term.Trim();
            query = query.Where(sale =>
                (sale.Client != null && sale.Client.FullName.Contains(normalized))
                || sale.Lines.Any(line => line.Product != null && line.Product.Description.Contains(normalized)));
        }

        return await query
            .OrderByDescending(sale => sale.SoldAt)
            .ThenByDescending(sale => sale.Id)
            .Take(100)
            .ToListAsync(cancellationToken);
    }

    public Task<Sale?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        BuildAggregateQuery(dbContext.Sales.AsNoTracking())
            .SingleOrDefaultAsync(sale => sale.Id == id, cancellationToken);

    public async Task SaveAsync(
        Sale sale,
        IReadOnlyList<SaleLine> lines,
        IReadOnlyDictionary<int, int> stockDeltas,
        CancellationToken cancellationToken = default)
    {
        if (sale.Id != 0)
        {
            throw new NotSupportedException("Sales are immutable in this MVP. Existing sales cannot be updated.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var persistedSale = new Sale
        {
            ClientId = sale.ClientId,
            SoldAt = sale.SoldAt,
            TotalAmount = sale.TotalAmount,
            IsActive = sale.IsActive,
            CreatedAtUtc = sale.CreatedAtUtc
        };

        dbContext.Sales.Add(persistedSale);
        await dbContext.SaveChangesAsync(cancellationToken);

        var persistedLines = lines.Select(line => new SaleLine
            {
                SaleId = persistedSale.Id,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                LineTotal = line.LineTotal,
                CreatedAtUtc = line.CreatedAtUtc
            })
            .ToList();

        dbContext.SaleLines.AddRange(persistedLines);

        foreach (var (productId, delta) in stockDeltas)
        {
            var product = await dbContext.Products.SingleOrDefaultAsync(current => current.Id == productId, cancellationToken)
                ?? throw new InvalidOperationException($"Product {productId} was not found.");
            product.CurrentStock += delta;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        sale.Id = persistedSale.Id;
    }

    public async Task SoftDeleteAsync(int saleId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var sale = await dbContext.Sales
            .Include(current => current.Lines)
            .SingleOrDefaultAsync(current => current.Id == saleId, cancellationToken)
            ?? throw new InvalidOperationException($"Sale {saleId} was not found.");

        if (!sale.IsActive)
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        sale.IsActive = false;

        var productIds = sale.Lines.Select(line => line.ProductId).Distinct().ToArray();
        var productsById = await dbContext.Products
            .Where(product => productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, cancellationToken);

        foreach (var line in sale.Lines)
        {
            if (!productsById.TryGetValue(line.ProductId, out var product))
            {
                throw new InvalidOperationException($"Product {line.ProductId} was not found.");
            }

            product.CurrentStock += line.Quantity;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static IQueryable<Sale> BuildAggregateQuery(IQueryable<Sale> query) =>
        query
            .Include(sale => sale.Client)
            .Include(sale => sale.Lines)
                .ThenInclude(line => line.Product);
}
