namespace VeterinaryApp.Application.Sales;

public sealed record SaleSummary(int Id, DateTime SoldAt, string ClientName, decimal TotalAmount, bool IsActive);

public sealed record SaleLineDetails(int ProductId, string ProductDescription, int Quantity, decimal UnitPrice, decimal LineTotal, bool ProductIsActive);

public sealed record SaleDetails(
    int Id,
    int ClientId,
    string ClientName,
    DateTime SoldAt,
    decimal TotalAmount,
    bool IsActive,
    IReadOnlyList<SaleLineDetails> Lines);

public sealed record SaveSaleLineRequest(int ProductId, int Quantity);

public sealed record SaveSaleRequest(int ClientId, DateTime SoldAt, IReadOnlyList<SaveSaleLineRequest> Lines);
