namespace StockFlow.Web.Models;

/// <summary>Sayfalama çubuğu; gidilemeyen yönün adresi <see langword="null"/> olur.</summary>
public sealed record PaginationViewModel(
    int CurrentPage,
    int TotalPages,
    string Label,
    string? PreviousUrl,
    string? NextUrl);
