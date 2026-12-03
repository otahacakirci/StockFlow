using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş ekranlarının salt-okunur sorgularını normalize eder ve düzenlenebilirlik kuralını uygular.
/// </summary>
internal sealed class OrderQueryService(IOrderQueries orderQueries) : IOrderQueryService
{
    public async Task<ServiceResult<OrderListResponse>> GetListAsync(
        OrderListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await orderQueries.ListAsync(criteria, cancellationToken);

        return ServiceResult<OrderListResponse>.Success(new OrderListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.Type,
            criteria.Status,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    public async Task<ServiceResult<OrderDetailResponse>> GetByIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await orderQueries.FindAsync(orderId, cancellationToken);

        return order is null
            ? OrderNotFound<OrderDetailResponse>()
            : ServiceResult<OrderDetailResponse>.Success(order);
    }

    public async Task<ServiceResult<OrderDraftEditResponse>> GetDraftForEditAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await orderQueries.FindForEditAsync(orderId, cancellationToken);

        if (order is null)
        {
            return OrderNotFound<OrderDraftEditResponse>();
        }

        if (order.Status != OrderStatus.Draft)
        {
            return ServiceResult<OrderDraftEditResponse>.Failure(new ServiceError(
                ServiceErrorCategory.BusinessRule,
                OrderServiceErrorCodes.OrderNotDraft,
                "Yalnızca taslak siparişler düzenlenebilir."));
        }

        return ServiceResult<OrderDraftEditResponse>.Success(order.Draft);
    }

    private static OrderListCriteria NormalizeQuery(OrderListRequest? query)
    {
        var searchTerm = string.IsNullOrWhiteSpace(query?.SearchTerm)
            ? null
            : query.SearchTerm.Trim();
        OrderType? type = query?.Type is { } requestedType && Enum.IsDefined(requestedType)
            ? requestedType
            : null;
        OrderStatus? status = query?.Status is { } requestedStatus && Enum.IsDefined(requestedStatus)
            ? requestedStatus
            : null;
        var sortOrder = query is not null && Enum.IsDefined(query.SortOrder)
            ? query.SortOrder
            : OrderSortOrder.DateDescending;
        var pageRequest = ListPagingPolicy.Normalize(query?.Page, query?.PageSize);

        return new OrderListCriteria(searchTerm, type, status, sortOrder, pageRequest);
    }

    private static ServiceResult<T> OrderNotFound<T>()
    {
        return ServiceResult<T>.Failure(new ServiceError(
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.OrderNotFound,
            "Sipariş bulunamadı."));
    }
}
