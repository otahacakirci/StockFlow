namespace StockFlow.Tests.Controllers;

/// <summary>
/// Controller'ın Application çıktısını ekran modeline eşleyip View'a verdiğini doğrular: model ilgili
/// <c>*ViewModel</c> tipindedir ve bütün alanları kaynak <c>*Response</c> ile aynıdır.
/// </summary>
internal static class ViewModelAssert
{
    public static void Mapped(object response, object? model)
    {
        Assert.NotNull(model);
        Assert.Equal(
            response.GetType().Name.Replace("Response", "ViewModel", StringComparison.Ordinal),
            model.GetType().Name);
        Assert.Equivalent(response, model, strict: true);
    }

    public static void MappedList<TResponse, TViewModel>(
        IReadOnlyList<TResponse> responses,
        IReadOnlyList<TViewModel> models)
        where TResponse : notnull
    {
        Assert.Equal(responses.Count, models.Count);
        for (var index = 0; index < responses.Count; index++)
        {
            Mapped(responses[index], models[index]);
        }
    }
}
