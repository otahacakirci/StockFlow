namespace StockFlow.Domain.Entities;

public enum OrderType
{
    Sale = 1,
    Purchase = 2
}

public enum OrderStatus
{
    Draft = 1,
    Confirmed = 2,
    Cancelled = 3
}

// Saklanan int değerleri kalıcı sözleşmedir (DEC-014); 1 ve 2 eski StockIn/StockOut satırlarıyla aynı anlamı taşır.
public enum StockMovementType
{
    PurchaseIn = 1,
    SaleOut = 2,
    OpeningBalance = 3,
    AdjustmentIn = 4,
    AdjustmentOut = 5,
    ReturnIn = 6,
    ReturnOut = 7,
    TransferIn = 8,
    TransferOut = 9
}
