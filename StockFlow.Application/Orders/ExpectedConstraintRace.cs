using StockFlow.Application.Common;
using StockFlow.Application.Ports;

namespace StockFlow.Application.Orders;

/// <summary>
/// Sipariş yazımında ön kontrol ile kayıt arasındaki yarışla ihlal edilebilen kısıtlar ve bu ihlalin tipli karşılığını
/// rollback sonrasında yeniden üreten çözümleyici (DEC-013, NFR-ERR-05). Çözümleyici ön kontrolle aynı hataları döner;
/// boş liste dönerse ihlal beklenmeyen kabul edilir ve exception yeniden fırlar.
/// </summary>
internal sealed record ExpectedConstraintRace(
    IReadOnlySet<PersistenceConstraint> Constraints,
    Func<CancellationToken, Task<IReadOnlyList<ServiceError>>> ResolveErrorsAsync);
