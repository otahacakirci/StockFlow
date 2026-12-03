using StockFlow.Domain.Entities;

namespace StockFlow.Application.StockMovements;

/// <summary>
/// Stok hareketi listesinin filtre, sıralama ve sayfalama isteği.
/// </summary>
public sealed record StockMovementListRequest
{
    public int? ProductId { get; init; }

    public int? OrderId { get; init; }

    public StockMovementType? Type { get; init; }

    public DateOnly? StartDate { get; init; }

    public DateOnly? EndDate { get; init; }

    public StockMovementSortOrder SortOrder { get; init; } =
        StockMovementSortOrder.DateDescending;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
