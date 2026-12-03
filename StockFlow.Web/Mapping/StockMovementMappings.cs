using StockFlow.Application.StockMovements;
using StockFlow.Web.ViewModels.StockMovements;

namespace StockFlow.Web.Mapping;

/// <summary>
/// Stok hareketi ekran modelleri ile Application DTO'ları arasındaki elle eşleme.
/// </summary>
internal static class StockMovementMappings
{
    internal static StockMovementListRequest ToRequest(this StockMovementListQueryModel query)
    {
        return new StockMovementListRequest
        {
            ProductId = query.ProductId,
            OrderId = query.OrderId,
            Type = query.Type,
            StartDate = query.StartDate,
            EndDate = query.EndDate,
            SortOrder = query.SortOrder,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    internal static StockMovementViewModel ToViewModel(this StockMovementResponse response)
    {
        return new StockMovementViewModel(
            response.Id,
            response.ProductId,
            response.ProductName,
            response.ProductSku,
            response.OrderId,
            response.OrderNumber,
            response.Type,
            response.Quantity,
            response.Description,
            response.MovementDateUtc);
    }

    internal static StockMovementListViewModel ToViewModel(this StockMovementListResponse response)
    {
        return new StockMovementListViewModel(
            response.Items.Select(ToViewModel).ToList(),
            response.ProductId,
            response.OrderId,
            response.Type,
            response.StartDate,
            response.EndDate,
            response.SortOrder,
            response.Page,
            response.PageSize,
            response.TotalCount,
            response.TotalPages);
    }
}
