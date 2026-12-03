using StockFlow.Domain.Entities;

namespace StockFlow.Application.StockMovements;

/// <summary>
/// Sayfalanmış stok hareketi listesi ve uygulanan filtreler.
/// </summary>
public sealed record StockMovementListResponse(
    IReadOnlyList<StockMovementResponse> Items,
    int? ProductId,
    int? OrderId,
    StockMovementType? Type,
    DateOnly? StartDate,
    DateOnly? EndDate,
    StockMovementSortOrder SortOrder,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
