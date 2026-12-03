using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Dashboard;

public sealed record DashboardRecentOrderViewModel(
    int Id,
    string OrderNumber,
    OrderType Type,
    OrderStatus Status,
    DateTimeOffset OrderDateUtc,
    decimal TotalAmount,
    string PartyName);
