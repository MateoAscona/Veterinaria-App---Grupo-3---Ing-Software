using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Products;
using VeterinaryApp.Domain.Sales;

namespace VeterinaryApp.Application.Sales;

public sealed class SaleService(
    ISaleRepository sales,
    IClientRepository clients,
    IProductRepository products,
    ICurrentSession session,
    IPermissionService permissions)
{
    public async Task<IReadOnlyList<SaleSummary>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        var results = await sales.SearchAsync(term, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<SaleDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var sale = await sales.GetByIdAsync(id, cancellationToken);
        return sale is null ? null : ToDetails(sale);
    }

    public async Task<SaveResult<int>> SaveAsync(SaveSaleRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission("guardar ventas");
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        var client = request.ClientId <= 0
            ? null
            : await clients.GetByIdAsync(request.ClientId, cancellationToken);

        if (client is null)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar un cliente válido.");
        }

        if (request.SoldAt == default)
        {
            return SaveResult<int>.Failure("La fecha de la venta es obligatoria.");
        }

        var normalizedLinesResult = NormalizeLines(request.Lines);
        if (!normalizedLinesResult.Succeeded)
        {
            return SaveResult<int>.Failure(normalizedLinesResult.ErrorMessage);
        }

        var normalizedLines = normalizedLinesResult.Value!;
        if (normalizedLines.Count == 0)
        {
            return SaveResult<int>.Failure("Es obligatorio agregar al menos un producto a la venta.");
        }

        var productsById = (await products.GetByIdsAsync(
                normalizedLines.Select(line => line.ProductId).ToArray(),
                cancellationToken))
            .ToDictionary(product => product.Id);

        foreach (var line in normalizedLines)
        {
            if (!productsById.TryGetValue(line.ProductId, out var product))
            {
                return SaveResult<int>.Failure("El producto indicado no existe.");
            }

            if (!product.IsActive)
            {
                return SaveResult<int>.Failure("Solo se pueden vender productos activos.");
            }
        }

        var stockError = ValidateStockAvailability(normalizedLines, productsById);
        if (stockError is not null)
        {
            return SaveResult<int>.Failure(stockError);
        }

        var saleLines = normalizedLines
            .Select(line => new SaleLine
            {
                ProductId = line.ProductId,
                Product = productsById[line.ProductId],
                Quantity = line.Quantity,
                UnitPrice = productsById[line.ProductId].SalePrice
            })
            .ToList();

        var sale = new Sale
        {
            ClientId = request.ClientId,
            Client = client,
            SoldAt = request.SoldAt,
            IsActive = true
        };

        sale.ReplaceLines(saleLines);

        var stockDeltas = saleLines.ToDictionary(line => line.ProductId, line => -line.Quantity);
        await sales.SaveAsync(sale, saleLines, stockDeltas, cancellationToken);
        return SaveResult<int>.Success(sale.Id);
    }

    public async Task<SaveResult<int>> DeleteAsync(int saleId, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission("eliminar ventas");
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        var sale = await sales.GetByIdAsync(saleId, cancellationToken);
        if (sale is null)
        {
            return SaveResult<int>.Failure("No se encontró la venta.");
        }

        if (!sale.IsActive)
        {
            return SaveResult<int>.Success(sale.Id);
        }

        await sales.SoftDeleteAsync(saleId, cancellationToken);
        return SaveResult<int>.Success(sale.Id);
    }

    private string? ValidateMutationPermission(string action)
    {
        var role = session.User?.Role;
        return role is null || !permissions.CanMutateSales(role)
            ? $"El usuario actual no puede {action}."
            : null;
    }

    private static SaveResult<IReadOnlyList<SaveSaleLineRequest>> NormalizeLines(IReadOnlyList<SaveSaleLineRequest> lines)
    {
        if (lines.Any(line => line.ProductId <= 0 || line.Quantity <= 0))
        {
            return SaveResult<IReadOnlyList<SaveSaleLineRequest>>.Failure("Cada línea debe indicar un producto válido con cantidad mayor a cero.");
        }

        var normalized = lines
            .GroupBy(line => line.ProductId)
            .Select(group => new SaveSaleLineRequest(group.Key, group.Sum(line => line.Quantity)))
            .OrderBy(line => line.ProductId)
            .ToList();

        return SaveResult<IReadOnlyList<SaveSaleLineRequest>>.Success(normalized);
    }

    private static string? ValidateStockAvailability(
        IReadOnlyList<SaveSaleLineRequest> lines,
        IReadOnlyDictionary<int, Product> productsById)
    {
        foreach (var line in lines)
        {
            if (!productsById.TryGetValue(line.ProductId, out var product) || product.CurrentStock < line.Quantity)
            {
                return "No hay stock suficiente para registrar la venta.";
            }
        }

        return null;
    }

    private static SaleSummary ToSummary(Sale sale) =>
        new(
            sale.Id,
            sale.SoldAt,
            sale.Client?.FullName ?? string.Empty,
            sale.TotalAmount,
            sale.IsActive);

    private static SaleDetails ToDetails(Sale sale) =>
        new(
            sale.Id,
            sale.ClientId,
            sale.Client?.FullName ?? string.Empty,
            sale.SoldAt,
            sale.TotalAmount,
            sale.IsActive,
            sale.Lines
                .OrderBy(line => line.Product?.Description ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .Select(line => new SaleLineDetails(
                    line.ProductId,
                    line.Product?.Description ?? string.Empty,
                    line.Quantity,
                    line.UnitPrice,
                    line.LineTotal,
                    line.Product?.IsActive ?? false))
                .ToList());
}
