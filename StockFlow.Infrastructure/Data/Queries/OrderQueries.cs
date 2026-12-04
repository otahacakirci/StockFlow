using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Queries;

internal sealed class OrderQueries(ApplicationDbContext dbContext) : IOrderQueries
{
    public async Task<PagedItems<OrderListItemResponse>> ListAsync(
        OrderListCriteria criteria,
        CancellationToken cancellationToken)
    {
        var orders = dbContext.Orders.AsNoTracking();

        if (criteria.SearchTerm is not null)
        {
            orders = orders.Where(order => order.OrderNumber.Contains(criteria.SearchTerm));
        }

        if (criteria.Type.HasValue)
        {
            orders = orders.Where(order => order.Type == criteria.Type.Value);
        }

        if (criteria.Status.HasValue)
        {
            orders = orders.Where(order => order.Status == criteria.Status.Value);
        }

        var totalCount = await orders.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(criteria.PageRequest, totalCount);

        var orderedOrders = criteria.SortOrder == OrderSortOrder.DateAscending
            ? orders.OrderBy(order => order.OrderDate).ThenBy(order => order.Id)
            : orders.OrderByDescending(order => order.OrderDate).ThenByDescending(order => order.Id);

        var items = await orderedOrders
            .Skip(page.Offset)
            .Take(page.PageSize)
            .Select(order => new OrderListItemResponse(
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

        return new PagedItems<OrderListItemResponse>(items, page.Page, page.PageSize, totalCount, page.TotalPages);
    }

    public Task<OrderDetailResponse?> FindAsync(int orderId, CancellationToken cancellationToken)
    {
        return dbContext.Orders
            .AsNoTracking()
            .Where(order => order.Id == orderId)
            .Select(order => new OrderDetailResponse(
                order.Id,
                order.OrderNumber,
                order.Type,
                order.Status,
                UtcDateTimePolicy.FromStorage(order.OrderDate),
                order.TotalAmount,
                order.CustomerId,
                order.Customer == null ? null : order.Customer.Name,
                order.SupplierId,
                order.Supplier == null ? null : order.Supplier.CompanyName,
                order.Items
                    .OrderBy(item => item.Id)
                    .Select(item => new OrderItemResponse(
                        item.Id,
                        item.ProductId,
                        item.Product.Name,
                        item.Product.Sku,
                        item.Quantity,
                        item.UnitPrice,
                        item.Quantity * item.UnitPrice))
                    .ToList(),
                RowVersionToken.Format(order.RowVersion)))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<OrderDraftEditSnapshot?> FindForEditAsync(int orderId, CancellationToken cancellationToken)
    {
        return dbContext.Orders
            .AsNoTracking()
            .Where(order => order.Id == orderId)
            .Select(order => new OrderDraftEditSnapshot(
                order.Status,
                new OrderDraftEditResponse(
                    order.Id,
                    order.OrderNumber,
                    UtcDateTimePolicy.FromStorage(order.OrderDate),
                    order.Type,
                    order.CustomerId,
                    order.SupplierId,
                    order.TotalAmount,
                    order.Items
                        .OrderBy(item => item.Id)
                        .Select(item => new OrderDraftEditItemResponse(
                            item.ProductId,
                            item.Product.Name,
                            item.Product.Sku,
                            item.Quantity,
                            item.UnitPrice))
                        .ToList(),
                    RowVersionToken.Format(order.RowVersion))))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
