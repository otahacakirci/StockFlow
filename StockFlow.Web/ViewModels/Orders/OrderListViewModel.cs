using StockFlow.Application.Orders;
using StockFlow.Domain.Entities;

namespace StockFlow.Web.ViewModels.Orders;

public sealed record OrderListViewModel(
    IReadOnlyList<OrderListItemViewModel> Items,
    string? SearchTerm,
    OrderType? Type,
    OrderStatus? Status,
    OrderSortOrder SortOrder,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
