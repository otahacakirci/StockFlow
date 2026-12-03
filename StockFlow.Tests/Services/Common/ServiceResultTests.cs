using StockFlow.Application.Common;

namespace StockFlow.Tests.Services.Common;

public sealed class ServiceResultTests
{
    private static readonly ServiceError First = new(
        ServiceErrorCategory.Validation,
        "test.first",
        "Birinci hata.",
        "Name");

    private static readonly ServiceError Second = new(
        ServiceErrorCategory.Validation,
        "test.second",
        "İkinci hata.");

    [Fact]
    public void Success_HasNoErrors()
    {
        Assert.True(ServiceResult.Success().IsSuccess);
        Assert.Null(ServiceResult.Success().Error);
        Assert.Empty(ServiceResult.Success().Errors);
        Assert.Empty(ServiceResult<int>.Success(1).Errors);
        Assert.Null(ServiceResult<int>.Success(1).Error);
    }

    [Fact]
    public void Failure_WithSingleError_KeepsExistingContract()
    {
        var result = ServiceResult.Failure(Second);
        var typed = ServiceResult<int>.Failure(Second);

        Assert.False(result.IsSuccess);
        Assert.Same(Second, result.Error);
        Assert.Same(Second, Assert.Single(result.Errors));
        Assert.False(typed.IsSuccess);
        Assert.Same(Second, typed.Error);
        Assert.Same(Second, Assert.Single(typed.Errors));
        Assert.Null(Second.Field);
    }

    [Fact]
    public void Failure_WithMultipleErrors_PreservesOrderAndFieldNames()
    {
        var source = new List<ServiceError> { First, Second };

        var result = ServiceResult.Failure(source);
        var typed = ServiceResult<int>.Failure(source);
        source.Clear();

        Assert.Equal([First, Second], result.Errors);
        Assert.Equal([First, Second], typed.Errors);
        Assert.Same(First, result.Error);
        Assert.Same(First, typed.Error);
        Assert.Equal("Name", typed.Errors[0].Field);
        Assert.False(typed.IsSuccess);
        Assert.Equal(default, typed.Value);
    }

    [Fact]
    public void Failure_RejectsEmptyNullItemsAndMixedCategories()
    {
        var otherCategory = Second with { Category = ServiceErrorCategory.NotFound };

        Assert.Throws<ArgumentException>(() => ServiceResult.Failure(Array.Empty<ServiceError>()));
        Assert.Throws<ArgumentException>(() => ServiceResult<int>.Failure([First, null!]));
        Assert.Throws<ArgumentException>(() => ServiceResult.Failure([First, otherCategory]));
        Assert.Throws<ArgumentNullException>(() => ServiceResult.Failure((ServiceError)null!));
        Assert.Throws<ArgumentNullException>(() => ServiceResult<int>.Failure((IReadOnlyList<ServiceError>)null!));
    }
}
