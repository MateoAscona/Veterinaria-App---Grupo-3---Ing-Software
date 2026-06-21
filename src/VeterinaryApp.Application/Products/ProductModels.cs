namespace VeterinaryApp.Application.Products;

public sealed record ProductSummary(int Id, string Description, string ProductTypeDescription, string SupplierName, decimal CostPrice, decimal SalePrice, int CurrentStock, int MinimumStock, bool IsLowStock, bool IsActive);

public sealed record ProductDetails(int Id, string Description, int ProductTypeId, string ProductTypeDescription, int SupplierId, string SupplierName, decimal CostPrice, decimal SalePrice, int CurrentStock, int MinimumStock, bool IsLowStock, bool IsActive);

public sealed record ProductLookupItem(int Id, string Description, bool IsActive);

public sealed record SupplierLookupItem(int Id, string Name, string? Phone, string? Email, string? Address, bool IsActive);

public sealed record SaveProductRequest(int? Id, string Description, int ProductTypeId, int SupplierId, decimal CostPrice, decimal SalePrice, int CurrentStock, int MinimumStock, bool IsActive);

public sealed record SaveProductTypeRequest(int? Id, string Description, bool IsActive);

public sealed record SaveSupplierRequest(int? Id, string Name, string? Phone, string? Email, string? Address, bool IsActive);
