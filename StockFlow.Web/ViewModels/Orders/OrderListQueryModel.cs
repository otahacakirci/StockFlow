using StockFlow.Application.Orders;
using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Orders;

public sealed class OrderListQueryModel
{
    public string? SearchTerm { get; set; }

    public OrderType? Type { get; set; }

    public OrderStatus? Status { get; set; }

    public OrderSortOrder SortOrder { get; set; } = OrderSortOrder.DateDescending;

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
