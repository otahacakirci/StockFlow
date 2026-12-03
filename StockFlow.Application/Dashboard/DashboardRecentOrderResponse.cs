using StockFlow.Domain.Entities;

namespace StockFlow.Application.Dashboard;

/// <summary>
/// Dashboard'daki son sipariş özeti.
/// </summary>
public sealed record DashboardRecentOrderResponse(
    int Id,
    string OrderNumber,
    OrderType Type,
    OrderStatus Status,
    DateTimeOffset OrderDateUtc,
    decimal TotalAmount,
    string PartyName);
