using VeterinaryApp.Application.Abstractions;
using VeterinaryApp.Application.Auth;
using VeterinaryApp.Application.Security;
using VeterinaryApp.Domain.Products;

namespace VeterinaryApp.Application.Products;

public sealed class ProductService(IProductRepository products, ICurrentSession session, IPermissionService permissions)
{
    public async Task<IReadOnlyList<ProductSummary>> SearchAsync(string? term, bool lowStockOnly = false, CancellationToken cancellationToken = default)
    {
        var results = await products.SearchAsync(term, lowStockOnly, cancellationToken);
        return results.Select(ToSummary).ToList();
    }

    public async Task<ProductDetails?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var product = await products.GetByIdAsync(id, cancellationToken);
        return product is null ? null : ToDetails(product);
    }

    public async Task<IReadOnlyList<ProductLookupItem>> ListTypesAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var types = await products.ListTypesAsync(activeOnly, cancellationToken);
        return types.Select(type => new ProductLookupItem(type.Id, type.Description, type.IsActive)).ToList();
    }

    public async Task<IReadOnlyList<SupplierLookupItem>> ListSuppliersAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var suppliers = await products.ListSuppliersAsync(activeOnly, cancellationToken);
        return suppliers.Select(supplier => new SupplierLookupItem(supplier.Id, supplier.Name, supplier.Phone, supplier.Email, supplier.Address, supplier.IsActive)).ToList();
    }

    public async Task<SaveResult<int>> SaveProductAsync(SaveProductRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission("productos");
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return SaveResult<int>.Failure("La descripción del producto es obligatoria.");
        }

        if (request.CostPrice < 0 || request.SalePrice < 0)
        {
            return SaveResult<int>.Failure("Los precios del producto no pueden ser negativos.");
        }

        if (request.CurrentStock < 0 || request.MinimumStock < 0)
        {
            return SaveResult<int>.Failure("El stock del producto no puede ser negativo.");
        }

        var type = await products.GetTypeByIdAsync(request.ProductTypeId, cancellationToken);
        if (request.ProductTypeId <= 0 || type is null || !type.IsActive)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar un tipo de producto activo.");
        }

        var supplier = await products.GetSupplierByIdAsync(request.SupplierId, cancellationToken);
        if (request.SupplierId <= 0 || supplier is null || !supplier.IsActive)
        {
            return SaveResult<int>.Failure("Es obligatorio seleccionar un proveedor activo.");
        }

        var product = new Product
        {
            Description = request.Description.Trim(),
            ProductTypeId = type.Id,
            ProductType = type,
            SupplierId = supplier.Id,
            Supplier = supplier
        };

        if (request.Id is > 0)
        {
            product = await products.GetByIdAsync(request.Id.GetValueOrDefault(), cancellationToken) ?? product;
            if (product.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró el producto.");
            }
        }

        product.Description = request.Description.Trim();
        product.ProductTypeId = type.Id;
        product.ProductType = type;
        product.SupplierId = supplier.Id;
        product.Supplier = supplier;
        product.CostPrice = request.CostPrice;
        product.SalePrice = request.SalePrice;
        product.CurrentStock = request.CurrentStock;
        product.MinimumStock = request.MinimumStock;
        product.IsActive = request.IsActive;

        await products.SaveProductAsync(product, cancellationToken);
        return SaveResult<int>.Success(product.Id);
    }

    public async Task<SaveResult<int>> SaveProductTypeAsync(SaveProductTypeRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission("tipos de producto");
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return SaveResult<int>.Failure("La descripción del tipo de producto es obligatoria.");
        }

        var description = request.Description.Trim();
        if (await products.GetActiveTypeByDescriptionAsync(description, request.Id, cancellationToken) is not null)
        {
            return SaveResult<int>.Failure("Ya existe un tipo de producto activo duplicado con esa descripción.");
        }

        var type = new ProductType { Description = description };
        if (request.Id is > 0)
        {
            type = await products.GetTypeByIdAsync(request.Id.GetValueOrDefault(), cancellationToken) ?? type;
            if (type.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró el tipo de producto.");
            }
        }

        type.Description = description;
        type.IsActive = request.IsActive;
        await products.SaveTypeAsync(type, cancellationToken);
        return SaveResult<int>.Success(type.Id);
    }

    public async Task<SaveResult<int>> SaveSupplierAsync(SaveSupplierRequest request, CancellationToken cancellationToken = default)
    {
        var permissionError = ValidateMutationPermission("proveedores");
        if (permissionError is not null)
        {
            return SaveResult<int>.Failure(permissionError);
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return SaveResult<int>.Failure("El nombre del proveedor es obligatorio.");
        }

        var name = request.Name.Trim();
        if (await products.GetActiveSupplierByNameAsync(name, request.Id, cancellationToken) is not null)
        {
            return SaveResult<int>.Failure("Ya existe un proveedor activo duplicado con ese nombre.");
        }

        var supplier = new Supplier { Name = name };
        if (request.Id is > 0)
        {
            supplier = await products.GetSupplierByIdAsync(request.Id.GetValueOrDefault(), cancellationToken) ?? supplier;
            if (supplier.Id == 0)
            {
                return SaveResult<int>.Failure("No se encontró el proveedor.");
            }
        }

        supplier.Name = name;
        supplier.Phone = Normalize(request.Phone);
        supplier.Email = Normalize(request.Email);
        supplier.Address = Normalize(request.Address);
        supplier.IsActive = request.IsActive;
        await products.SaveSupplierAsync(supplier, cancellationToken);
        return SaveResult<int>.Success(supplier.Id);
    }

    private string? ValidateMutationPermission(string noun)
    {
        var role = session.User?.Role;
        return role is null || !permissions.CanMutateProducts(role)
            ? $"El usuario actual no puede guardar {noun}."
            : null;
    }

    private static ProductSummary ToSummary(Product product) =>
        new(product.Id, product.Description, product.ProductType?.Description ?? string.Empty, product.Supplier?.Name ?? string.Empty, product.CostPrice, product.SalePrice, product.CurrentStock, product.MinimumStock, IsLowStock(product), product.IsActive);

    private static ProductDetails ToDetails(Product product) =>
        new(product.Id, product.Description, product.ProductTypeId, product.ProductType?.Description ?? string.Empty, product.SupplierId, product.Supplier?.Name ?? string.Empty, product.CostPrice, product.SalePrice, product.CurrentStock, product.MinimumStock, IsLowStock(product), product.IsActive);

    private static bool IsLowStock(Product product) => product.CurrentStock <= product.MinimumStock;

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
