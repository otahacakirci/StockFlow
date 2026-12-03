using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.StockMovements;

/// <summary>
/// Stok hareketi ekranlarının tarih aralığı doğrulamasını ve sorgu normalizasyonunu yönetir.
/// </summary>
internal sealed class StockMovementQueryService(IStockMovementQueries stockMovementQueries)
    : IStockMovementQueryService
{
    public async Task<ServiceResult<StockMovementListResponse>> GetListAsync(
        StockMovementListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        if (query?.StartDate is { } startDate
            && query.EndDate is { } endDate
            && startDate > endDate)
        {
            return ServiceResult<StockMovementListResponse>.Failure(new ServiceError(
                ServiceErrorCategory.Validation,
                StockMovementQueryServiceErrorCodes.InvalidDateRange,
                "Başlangıç tarihi bitiş tarihinden sonra olamaz."));
        }

        var normalizedQuery = NormalizeQuery(query);
        var result = await stockMovementQueries.ListAsync(ToCriteria(normalizedQuery), cancellationToken);

        return ServiceResult<StockMovementListResponse>.Success(new StockMovementListResponse(
            result.Items,
            normalizedQuery.ProductId,
            normalizedQuery.OrderId,
            normalizedQuery.Type,
            normalizedQuery.StartDate,
            normalizedQuery.EndDate,
            normalizedQuery.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    public async Task<ServiceResult<StockMovementResponse>> GetByIdAsync(
        int stockMovementId,
        CancellationToken cancellationToken = default)
    {
        var movement = await stockMovementQueries.FindAsync(stockMovementId, cancellationToken);

        return movement is null
            ? ServiceResult<StockMovementResponse>.Failure(new ServiceError(
                ServiceErrorCategory.NotFound,
                StockMovementQueryServiceErrorCodes.StockMovementNotFound,
                "Stok hareketi bulunamadı."))
            : ServiceResult<StockMovementResponse>.Success(movement);
    }

    private static NormalizedStockMovementListQuery NormalizeQuery(
        StockMovementListRequest? query)
    {
        var productId = query?.ProductId > 0 ? query.ProductId : null;
        var orderId = query?.OrderId > 0 ? query.OrderId : null;
        StockMovementType? type = query?.Type is { } requestedType
            && Enum.IsDefined(requestedType)
                ? requestedType
                : null;
        var sortOrder = query is not null && Enum.IsDefined(query.SortOrder)
            ? query.SortOrder
            : StockMovementSortOrder.DateDescending;
        var pageRequest = ListPagingPolicy.Normalize(query?.Page, query?.PageSize);

        return new NormalizedStockMovementListQuery(
            productId,
            orderId,
            type,
            query?.StartDate,
            query?.EndDate,
            sortOrder,
            pageRequest);
    }

    // Gün filtreleri yarı-açık UTC sınırlarına burada çevrilir (FR-QUERY-07, DEC-017).
    private static StockMovementListCriteria ToCriteria(NormalizedStockMovementListQuery query)
    {
        return new StockMovementListCriteria(
            query.ProductId,
            query.OrderId,
            query.Type,
            query.StartDate is { } firstDate ? UtcDateTimePolicy.StartInclusive(firstDate) : null,
            query.EndDate is { } lastDate ? UtcDateTimePolicy.EndExclusive(lastDate) : null,
            query.SortOrder,
            query.PageRequest);
    }

    private sealed record NormalizedStockMovementListQuery(
        int? ProductId,
        int? OrderId,
        StockMovementType? Type,
        DateOnly? StartDate,
        DateOnly? EndDate,
        StockMovementSortOrder SortOrder,
        NormalizedPageRequest PageRequest);
}
