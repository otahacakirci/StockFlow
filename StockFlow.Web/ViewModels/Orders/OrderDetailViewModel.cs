using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Orders;

public sealed record OrderDetailViewModel(
    int Id,
    string OrderNumber,
    OrderType Type,
    OrderStatus Status,
    DateTimeOffset OrderDateUtc,
    decimal TotalAmount,
    int? CustomerId,
    string? CustomerName,
    int? SupplierId,
    string? SupplierCompanyName,
    IReadOnlyList<OrderItemViewModel> Items,
    string RowVersion);
