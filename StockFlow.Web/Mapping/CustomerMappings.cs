using StockFlow.Application.Customers;
using StockFlow.Web.ViewModels.Customers;

namespace StockFlow.Web.Mapping;

/// <summary>
/// Customer ekran modelleri ile Application DTO'ları arasındaki elle eşleme.
/// </summary>
internal static class CustomerMappings
{
    internal static CustomerRequest ToRequest(this CustomerInputModel input)
    {
        return new CustomerRequest
        {
            Name = input.Name,
            Email = input.Email,
            Phone = input.Phone,
            Address = input.Address
        };
    }

    internal static CustomerListRequest ToRequest(this CustomerListQueryModel query)
    {
        return new CustomerListRequest
        {
            SearchTerm = query.SearchTerm,
            SortOrder = query.SortOrder,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    internal static CustomerViewModel ToViewModel(this CustomerResponse response)
    {
        return new CustomerViewModel(
            response.Id,
            response.Name,
            response.Email,
            response.Phone,
            response.Address,
            response.OrderCount);
    }

    internal static CustomerListViewModel ToViewModel(this CustomerListResponse response)
    {
        return new CustomerListViewModel(
            response.Items.Select(ToViewModel).ToList(),
            response.SearchTerm,
            response.SortOrder,
            response.Page,
            response.PageSize,
            response.TotalCount,
            response.TotalPages);
    }

    internal static CustomerSelectionOptionViewModel ToViewModel(this CustomerSelectionOptionResponse response)
    {
        return new CustomerSelectionOptionViewModel(
            response.Id,
            response.Name);
    }

    internal static IReadOnlyList<CustomerSelectionOptionViewModel> ToViewModels(
        this IReadOnlyList<CustomerSelectionOptionResponse> responses)
    {
        return responses.Select(ToViewModel).ToList();
    }
}
