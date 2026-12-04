using StockFlow.Application.Orders;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Web.Mapping;

/// <summary>
/// Sipariş ekran modelleri ile Application DTO'ları arasındaki elle eşleme.
/// </summary>
internal static class OrderMappings
{
    /// <summary>Birim fiyat ve toplam girdi modelinde de istekte de yoktur; sunucu hesaplar (AC-05).</summary>
    internal static OrderDraftRequest ToRequest(this OrderDraftInputModel input)
    {
        return new OrderDraftRequest
        {
            Type = input.Type,
            CustomerId = input.CustomerId,
            SupplierId = input.SupplierId,
            Items = input.Items?.Select(ToRequest).ToList() ?? [],
            RowVersion = input.RowVersion
        };
    }

    internal static OrderDraftActionRequest ToRequest(this OrderDraftActionInputModel input)
    {
        return new OrderDraftActionRequest
        {
            RowVersion = input.RowVersion
        };
    }

    internal static OrderItemRequest ToRequest(this OrderItemInputModel input)
    {
        return new OrderItemRequest
        {
            ProductId = input.ProductId,
            Quantity = input.Quantity
        };
    }

    internal static OrderListRequest ToRequest(this OrderListQueryModel query)
    {
        return new OrderListRequest
        {
            SearchTerm = query.SearchTerm,
            Type = query.Type,
            Status = query.Status,
            SortOrder = query.SortOrder,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    /// <summary>Düzenleme formunu mevcut Draft taraf, kalemler ve satır sürümüyle doldurur.</summary>
    internal static OrderDraftInputModel ToInputModel(this OrderDraftEditResponse draft)
    {
        return new OrderDraftInputModel
        {
            Type = draft.Type,
            CustomerId = draft.CustomerId,
            SupplierId = draft.SupplierId,
            Items = draft.Items.Select(item => new OrderItemInputModel
            {
                ProductId = item.ProductId,
                Quantity = item.Quantity
            }).ToList(),
            RowVersion = draft.RowVersion
        };
    }

    internal static OrderListItemViewModel ToViewModel(this OrderListItemResponse response)
    {
        return new OrderListItemViewModel(
            response.Id,
            response.OrderNumber,
            response.Type,
            response.Status,
            response.OrderDateUtc,
            response.TotalAmount,
            response.PartyName,
            response.ItemCount);
    }

    internal static OrderListViewModel ToViewModel(this OrderListResponse response)
    {
        return new OrderListViewModel(
            response.Items.Select(ToViewModel).ToList(),
            response.SearchTerm,
            response.Type,
            response.Status,
            response.SortOrder,
            response.Page,
            response.PageSize,
            response.TotalCount,
            response.TotalPages);
    }

    internal static OrderItemViewModel ToViewModel(this OrderItemResponse response)
    {
        return new OrderItemViewModel(
            response.Id,
            response.ProductId,
            response.ProductName,
            response.ProductSku,
            response.Quantity,
            response.UnitPrice,
            response.LineTotal);
    }

    internal static OrderDetailViewModel ToViewModel(this OrderDetailResponse response)
    {
        return new OrderDetailViewModel(
            response.Id,
            response.OrderNumber,
            response.Type,
            response.Status,
            response.OrderDateUtc,
            response.TotalAmount,
            response.CustomerId,
            response.CustomerName,
            response.SupplierId,
            response.SupplierCompanyName,
            response.Items.Select(ToViewModel).ToList(),
            response.RowVersion);
    }
}
