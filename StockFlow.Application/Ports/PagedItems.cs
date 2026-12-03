namespace StockFlow.Application.Ports;

/// <summary>Sorgu portunun çözülmüş sayfa bilgisiyle döndürdüğü tek sayfalık sonuç.</summary>
public sealed record PagedItems<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
