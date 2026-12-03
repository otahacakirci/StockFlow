using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Orders;

public sealed record OrderListItemViewModel(
    int Id,
    string OrderNumber,
    OrderType Type,
    OrderStatus Status,
    DateTimeOffset OrderDateUtc,
    decimal TotalAmount,
    string PartyName,
    int ItemCount);
