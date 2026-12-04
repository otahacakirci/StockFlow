namespace StockFlow.Web.ViewModels.Orders;

/// <summary>
/// Draft onay, iptal ve silme sayfalarının gönderdiği satır sürümü (gizli alan, DEC-019). Eksik veya bayat değer
/// Service'te çakışmadır; bu yüzden zorunlu alan doğrulaması taşımaz.
/// </summary>
public sealed class OrderDraftActionInputModel
{
    public string? RowVersion { get; set; }
}
