using StockFlow.Application.Common;
using StockFlow.Application.StockMovements;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>Normalize edilmiş stok hareketi ölçütleri; tarih sınırları yarı-açık UTC aralığıdır (DEC-017).</summary>
public sealed record StockMovementListCriteria(
    int? ProductId,
    int? OrderId,
    StockMovementType? Type,
    DateTime? StartInclusiveUtc,
    DateTime? EndExclusiveUtc,
    StockMovementSortOrder SortOrder,
    NormalizedPageRequest PageRequest);

/// <summary>Salt-okunur stok hareketi sorgu portu.</summary>
public interface IStockMovementQueries
{
    Task<PagedItems<StockMovementResponse>> ListAsync(
        StockMovementListCriteria criteria,
        CancellationToken cancellationToken);

    Task<StockMovementResponse?> FindAsync(int stockMovementId, CancellationToken cancellationToken);
}
