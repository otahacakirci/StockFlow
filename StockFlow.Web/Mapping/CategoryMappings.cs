using StockFlow.Application.Categories;
using StockFlow.Web.ViewModels.Categories;

namespace StockFlow.Web.Mapping;

/// <summary>
/// Category ekran modelleri ile Application DTO'ları arasındaki elle eşleme.
/// </summary>
internal static class CategoryMappings
{
    internal static CategoryRequest ToRequest(this CategoryInputModel input)
    {
        return new CategoryRequest
        {
            Name = input.Name
        };
    }

    internal static CategoryListRequest ToRequest(this CategoryListQueryModel query)
    {
        return new CategoryListRequest
        {
            SearchTerm = query.SearchTerm,
            SortOrder = query.SortOrder,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    internal static CategoryViewModel ToViewModel(this CategoryResponse response)
    {
        return new CategoryViewModel(
            response.Id,
            response.Name,
            response.ProductCount);
    }

    internal static CategoryListViewModel ToViewModel(this CategoryListResponse response)
    {
        return new CategoryListViewModel(
            response.Items.Select(ToViewModel).ToList(),
            response.SearchTerm,
            response.SortOrder,
            response.Page,
            response.PageSize,
            response.TotalCount,
            response.TotalPages);
    }

    internal static CategorySelectionOptionViewModel ToViewModel(this CategorySelectionOptionResponse response)
    {
        return new CategorySelectionOptionViewModel(
            response.Id,
            response.Name);
    }

    internal static IReadOnlyList<CategorySelectionOptionViewModel> ToViewModels(
        this IReadOnlyList<CategorySelectionOptionResponse> responses)
    {
        return responses.Select(ToViewModel).ToList();
    }
}
