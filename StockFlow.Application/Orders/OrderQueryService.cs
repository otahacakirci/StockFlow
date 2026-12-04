using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş ekranlarının salt-okunur sorgularını normalize eder ve düzenlenebilirlik kuralını uygular.
/// </summary>
internal sealed class OrderQueryService(
    IOrderQueries orderQueries,
    ICustomerQueries customerQueries,
    ISupplierQueries supplierQueries,
    IProductQueries productQueries) : IOrderQueryService
{
    public async Task<OrderListResponse> GetListAsync(
        OrderListRequest? query = null,
        CancellationToken cancellationToken = default)
    {
        var criteria = NormalizeQuery(query);
        var result = await orderQueries.ListAsync(criteria, cancellationToken);

        return new OrderListResponse(
            result.Items,
            criteria.SearchTerm,
            criteria.Type,
            criteria.Status,
            criteria.SortOrder,
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages);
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

    // Sorgular aynı değişiklik izleyicisini paylaştığı için sırayla çalışır.
    public async Task<OrderDraftFormOptionsResponse> GetDraftFormOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var customers = await customerQueries.ListSelectionOptionsAsync(cancellationToken);
        var suppliers = await supplierQueries.ListSelectionOptionsAsync(cancellationToken);
        var products = await productQueries.ListSelectionOptionsAsync(cancellationToken);

        return new OrderDraftFormOptionsResponse(customers, suppliers, products);
    }

    private static OrderListCriteria NormalizeQuery(OrderListRequest? query)
    {
        return new OrderListCriteria(
            ListQueryPolicy.NormalizeSearchTerm(query?.SearchTerm),
            ListQueryPolicy.NormalizeFilter(query?.Type),
            ListQueryPolicy.NormalizeFilter(query?.Status),
            ListQueryPolicy.NormalizeSortOrder(query?.SortOrder, OrderSortOrder.DateDescending),
            ListPagingPolicy.Normalize(query?.Page, query?.PageSize));
    }

    private static ServiceResult<T> OrderNotFound<T>()
    {
        return ServiceResult<T>.Failure(new ServiceError(
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.OrderNotFound,
            "Sipariş bulunamadı."));
    }
}
