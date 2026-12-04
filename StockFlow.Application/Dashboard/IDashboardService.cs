namespace StockFlow.Application.Dashboard;

/// <summary>
/// Dashboard metrikleri ve son siparişler için salt-okunur Service sözleşmesini tanımlar.
/// </summary>
public interface IDashboardService
{
    /// <summary>
    /// Temel kayıt/stok/satış metriklerini ve son sipariş özetlerini güvenli bir çıktı modeliyle döndürür.
    /// </summary>
    Task<DashboardResponse> GetAsync(
        CancellationToken cancellationToken = default);
}
