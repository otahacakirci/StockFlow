using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Web.Services.Common;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Web.Services.Orders;

/// <summary>
/// Sipariş ekranlarının salt-okunur, filtreli ve projection tabanlı veri ihtiyaçlarını yönetir.
/// </summary>
internal sealed class OrderQueryService(ApplicationDbContext dbContext) : IOrderQueryService
{
    public async Task<ServiceResult<OrderListViewModel>> GetListAsync(
        OrderListQueryModel? query = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = NormalizeQuery(query);
        var orders = dbContext.Orders.AsNoTracking();

        if (normalizedQuery.SearchTerm is not null)
        {
            orders = orders.Where(order => order.OrderNumber.Contains(normalizedQuery.SearchTerm));
        }

        if (normalizedQuery.Type.HasValue)
        {
            orders = orders.Where(order => order.Type == normalizedQuery.Type.Value);
        }

        if (normalizedQuery.Status.HasValue)
        {
            orders = orders.Where(order => order.Status == normalizedQuery.Status.Value);
        }

        var totalCount = await orders.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(normalizedQuery.PageRequest, totalCount);

        var orderedOrders = normalizedQuery.SortOrder == OrderSortOrder.DateAscending
            ? orders.OrderBy(order => order.OrderDate).ThenBy(order => order.Id)
            : orders.OrderByDescending(order => order.OrderDate).ThenByDescending(order => order.Id);

        var items = await orderedOrders
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(order => new OrderListItemViewModel(
                order.Id,
                order.OrderNumber,
                order.Type,
                order.Status,
                UtcDateTimePolicy.FromStorage(order.OrderDate),
                order.TotalAmount,
                order.Type == OrderType.Sale
                    ? order.Customer!.Name
                    : order.Supplier!.CompanyName,
                order.Items.Count))
            .ToListAsync(cancellationToken);

        return ServiceResult<OrderListViewModel>.Success(new OrderListViewModel(
            items,
            normalizedQuery.SearchTerm,
            normalizedQuery.Type,
            normalizedQuery.Status,
            normalizedQuery.SortOrder,
            page.Page,
            page.PageSize,
            totalCount,
            page.TotalPages));
    }

    public async Task<ServiceResult<OrderDetailViewModel>> GetByIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await dbContext.Orders
            .AsNoTracking()
            .Where(candidate => candidate.Id == orderId)
            .Select(candidate => new OrderDetailViewModel(
                candidate.Id,
                candidate.OrderNumber,
                candidate.Type,
                candidate.Status,
                UtcDateTimePolicy.FromStorage(candidate.OrderDate),
                candidate.TotalAmount,
                candidate.CustomerId,
                candidate.Customer == null ? null : candidate.Customer.Name,
                candidate.SupplierId,
                candidate.Supplier == null ? null : candidate.Supplier.CompanyName,
                candidate.Items
                    .OrderBy(item => item.Id)
                    .Select(item => new OrderItemViewModel(
                        item.Id,
                        item.ProductId,
                        item.Product.Name,
                        item.Product.Sku,
                        item.Quantity,
                        item.UnitPrice,
                        item.Quantity * item.UnitPrice))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

        return order is null
            ? OrderNotFound<OrderDetailViewModel>()
            : ServiceResult<OrderDetailViewModel>.Success(order);
    }

    public async Task<ServiceResult<OrderDraftEditViewModel>> GetDraftForEditAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await dbContext.Orders
            .AsNoTracking()
            .Where(candidate => candidate.Id == orderId)
            .Select(candidate => new DraftEditProjection(
                candidate.Status,
                new OrderDraftEditViewModel(
                    candidate.Id,
                    candidate.OrderNumber,
                    UtcDateTimePolicy.FromStorage(candidate.OrderDate),
                    candidate.Type,
                    candidate.CustomerId,
                    candidate.SupplierId,
                    candidate.TotalAmount,
                    candidate.Items
                        .OrderBy(item => item.Id)
                        .Select(item => new OrderDraftEditItemViewModel(
                            item.ProductId,
                            item.Product.Name,
                            item.Product.Sku,
                            item.Quantity,
                            item.UnitPrice))
                        .ToList())))
            .SingleOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            return OrderNotFound<OrderDraftEditViewModel>();
        }

        if (order.Status != OrderStatus.Draft)
        {
            return ServiceResult<OrderDraftEditViewModel>.Failure(new ServiceError(
                ServiceErrorCategory.BusinessRule,
                OrderServiceErrorCodes.OrderNotDraft,
                "Yalnızca taslak siparişler düzenlenebilir."));
        }

        return ServiceResult<OrderDraftEditViewModel>.Success(order.Model);
    }

    private static NormalizedOrderListQuery NormalizeQuery(OrderListQueryModel? query)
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

        return new NormalizedOrderListQuery(searchTerm, type, status, sortOrder, pageRequest);
    }

    private static ServiceResult<T> OrderNotFound<T>()
    {
        return ServiceResult<T>.Failure(new ServiceError(
            ServiceErrorCategory.NotFound,
            OrderServiceErrorCodes.OrderNotFound,
            "Sipariş bulunamadı."));
    }

    private sealed record NormalizedOrderListQuery(
        string? SearchTerm,
        OrderType? Type,
        OrderStatus? Status,
        OrderSortOrder SortOrder,
        NormalizedPageRequest PageRequest);

    private sealed record DraftEditProjection(
        OrderStatus Status,
        OrderDraftEditViewModel Model);
}
