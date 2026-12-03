using StockFlow.Application.Suppliers;
using StockFlow.Web.ViewModels.Suppliers;

namespace StockFlow.Web.Mapping;

/// <summary>
/// Supplier ekran modelleri ile Application DTO'ları arasındaki elle eşleme.
/// </summary>
internal static class SupplierMappings
{
    internal static SupplierRequest ToRequest(this SupplierInputModel input)
    {
        return new SupplierRequest
        {
            CompanyName = input.CompanyName,
            Email = input.Email,
            Phone = input.Phone,
            Address = input.Address
        };
    }

    internal static SupplierListRequest ToRequest(this SupplierListQueryModel query)
    {
        return new SupplierListRequest
        {
            SearchTerm = query.SearchTerm,
            SortOrder = query.SortOrder,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    internal static SupplierViewModel ToViewModel(this SupplierResponse response)
    {
        return new SupplierViewModel(
            response.Id,
            response.CompanyName,
            response.Email,
            response.Phone,
            response.Address,
            response.OrderCount);
    }

    internal static SupplierListViewModel ToViewModel(this SupplierListResponse response)
    {
        return new SupplierListViewModel(
            response.Items.Select(ToViewModel).ToList(),
            response.SearchTerm,
            response.SortOrder,
            response.Page,
            response.PageSize,
            response.TotalCount,
            response.TotalPages);
    }

    internal static SupplierSelectionOptionViewModel ToViewModel(this SupplierSelectionOptionResponse response)
    {
        return new SupplierSelectionOptionViewModel(
            response.Id,
            response.CompanyName);
    }

    internal static IReadOnlyList<SupplierSelectionOptionViewModel> ToViewModels(
        this IReadOnlyList<SupplierSelectionOptionResponse> responses)
    {
        return responses.Select(ToViewModel).ToList();
    }
}
