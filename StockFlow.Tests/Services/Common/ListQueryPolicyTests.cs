using StockFlow.Application.Categories;
using StockFlow.Application.Common;
using StockFlow.Domain.Entities;

namespace StockFlow.Tests.Services.Common;

public sealed class ListQueryPolicyTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  kalem  ", "kalem")]
    public void NormalizeSearchTerm_TrimsAndDropsBlankValues(string? searchTerm, string? expected)
    {
        Assert.Equal(expected, ListQueryPolicy.NormalizeSearchTerm(searchTerm));
    }

    [Theory]
    [InlineData(null, CategorySortOrder.NameAscending)]
    [InlineData((CategorySortOrder)int.MaxValue, CategorySortOrder.NameAscending)]
    [InlineData(CategorySortOrder.NameDescending, CategorySortOrder.NameDescending)]
    public void NormalizeSortOrder_FallsBackForMissingOrUndefinedValues(
        CategorySortOrder? requested,
        CategorySortOrder expected)
    {
        Assert.Equal(expected, ListQueryPolicy.NormalizeSortOrder(requested, CategorySortOrder.NameAscending));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData((OrderStatus)int.MaxValue, null)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Confirmed)]
    public void NormalizeFilter_IgnoresUndefinedValues(OrderStatus? requested, OrderStatus? expected)
    {
        Assert.Equal(expected, ListQueryPolicy.NormalizeFilter(requested));
    }
}
