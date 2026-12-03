using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Orders;

public sealed record OrderDraftEditViewModel(
    int Id,
    string OrderNumber,
    DateTimeOffset OrderDateUtc,
    OrderType Type,
    int? CustomerId,
    int? SupplierId,
    decimal TotalAmount,
    IReadOnlyList<OrderDraftEditItemViewModel> Items);
