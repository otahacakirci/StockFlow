namespace StockFlow.Domain.Entities;

/// <summary>
/// Stok defterinin değişmez kaydı. Yalnız <see cref="Product.AdjustStock"/> tarafından, stok değişikliğiyle aynı anda
/// oluşturulur; miktar pozitiftir, yön ve sipariş bağı türden okunur (FR-STOCK-06).
/// </summary>
public class StockMovement
{
    public const int MaximumDescriptionLength = 500;

    private StockMovement()
    {
    }

    public int Id { get; private set; }

    public int? OrderId { get; private set; }

    public Order? Order { get; private set; }

    public int ProductId { get; private set; }

    public Product Product { get; private set; } = null!;

    public StockMovementType Type { get; private set; }

    public int Quantity { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public DateTime MovementDate { get; private set; }

    internal static StockMovement Create(
        Product product,
        Order? order,
        StockMovementType type,
        int quantity,
        string description,
        DateTime movementDateUtc)
    {
        return new StockMovement
        {
            Product = product,
            ProductId = product.Id,
            Order = order,
            OrderId = order is { Id: > 0 } ? order.Id : null,
            Type = type,
            Quantity = quantity,
            Description = DomainGuard.RequiredText(description, MaximumDescriptionLength, nameof(Description)),
            MovementDate = movementDateUtc
        };
    }
}
