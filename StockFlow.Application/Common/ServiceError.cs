namespace StockFlow.Application.Common;

/// <summary>
/// Service katmanındaki beklenen bir hatanın kategorisini, kararlı kodunu ve güvenli kullanıcı mesajını taşır.
/// <paramref name="Field"/> doluysa hatanın ait olduğu alanın girdi modeline göre yoludur (ör. <c>Name</c>, <c>Items[1].Quantity</c>).
/// </summary>
public sealed record ServiceError(
    ServiceErrorCategory Category,
    string Code,
    string Message,
    string? Field = null);
