namespace StockFlow.Domain.Entities;

/// <summary>Taslak sipariş kalemi isteği: ürün ve miktar. Birim fiyat ürünün güncel fiyatından domain'de alınır.</summary>
public readonly record struct OrderLine(Product Product, int Quantity);
