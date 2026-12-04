using StockFlow.Application.Products;
using StockFlow.Web.ViewModels.Products;

namespace StockFlow.Web.Mapping;

/// <summary>
/// Product ekran modelleri ile Application DTO'ları arasındaki elle eşleme.
/// </summary>
internal static class ProductMappings
{
    internal static CreateProductRequest ToRequest(this ProductCreateInputModel input)
    {
        return new CreateProductRequest
        {
            Name = input.Name,
            Sku = input.Sku,
            Price = input.Price,
            StockQuantity = input.StockQuantity,
            MinimumStockQuantity = input.MinimumStockQuantity,
            CategoryId = input.CategoryId
        };
    }

    internal static UpdateProductRequest ToRequest(this ProductUpdateInputModel input)
    {
        return new UpdateProductRequest
        {
            Name = input.Name,
            Sku = input.Sku,
            Price = input.Price,
            MinimumStockQuantity = input.MinimumStockQuantity,
            CategoryId = input.CategoryId,
            RowVersion = input.RowVersion
        };
    }

    internal static ProductListRequest ToRequest(this ProductListQueryModel query)
    {
        return new ProductListRequest
        {
            SearchTerm = query.SearchTerm,
            CategoryId = query.CategoryId,
            LowStockOnly = query.LowStockOnly,
            SortOrder = query.SortOrder,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    /// <summary>Düzenleme formunu mevcut ürün değerleri ve satır sürümüyle doldurur; stok formda taşınmaz.</summary>
    internal static ProductUpdateInputModel ToInputModel(this ProductResponse response)
    {
        return new ProductUpdateInputModel
        {
            Name = response.Name,
            Sku = response.Sku,
            Price = response.Price,
            MinimumStockQuantity = response.MinimumStockQuantity,
            CategoryId = response.CategoryId,
            RowVersion = response.RowVersion
        };
    }

    internal static ProductViewModel ToViewModel(this ProductResponse response)
    {
        return new ProductViewModel(
            response.Id,
            response.Name,
            response.Sku,
            response.Price,
            response.StockQuantity,
            response.MinimumStockQuantity,
            response.CategoryId,
            response.CategoryName,
            response.IsLowStock,
            response.CanDelete,
            response.RowVersion);
    }

    internal static ProductListViewModel ToViewModel(this ProductListResponse response)
    {
        return new ProductListViewModel(
            response.Items.Select(ToViewModel).ToList(),
            response.SearchTerm,
            response.CategoryId,
            response.LowStockOnly,
            response.SortOrder,
            response.Page,
            response.PageSize,
            response.TotalCount,
            response.TotalPages);
    }

    internal static ProductSelectionOptionViewModel ToViewModel(this ProductSelectionOptionResponse response)
    {
        return new ProductSelectionOptionViewModel(
            response.Id,
            response.Name,
            response.Sku);
    }

    internal static IReadOnlyList<ProductSelectionOptionViewModel> ToViewModels(
        this IReadOnlyList<ProductSelectionOptionResponse> responses)
    {
        return responses.Select(ToViewModel).ToList();
    }
}
