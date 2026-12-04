namespace StockFlow.Web.Models;

/// <summary>
/// Ortak <c>Shared/NotFound</c> görünümünün metinleri ve dönülecek listenin controller'ı (FR-UX-06).
/// </summary>
public sealed record NotFoundViewModel(
    string Title,
    string Heading,
    string Description,
    string ListController,
    string ListLinkText);
