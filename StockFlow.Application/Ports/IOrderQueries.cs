using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Ports;

/// <summary>Normalize edilmiş sipariş listesi ölçütleri.</summary>
public sealed record OrderListCriteria(
    string? SearchTerm,
    OrderType? Type,
    OrderStatus? Status,
    OrderSortOrder SortOrder,
    NormalizedPageRequest PageRequest);

/// <summary>Düzenleme verisi ve düzenlenebilirlik kararı için gereken sipariş durumu.</summary>
public sealed record OrderDraftEditSnapshot(
    OrderStatus Status,
    OrderDraftEditResponse Draft);

/// <summary>Salt-okunur sipariş sorgu portu.</summary>
public interface IOrderQueries
{
    Task<PagedItems<OrderListItemResponse>> ListAsync(OrderListCriteria criteria, CancellationToken cancellationToken);

    Task<OrderDetailResponse?> FindAsync(int orderId, CancellationToken cancellationToken);

    Task<OrderDraftEditSnapshot?> FindForEditAsync(int orderId, CancellationToken cancellationToken);
}
