using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.Dashboard;

/// <summary>
/// Dashboard metriklerini ve son siparişleri salt-okunur sorgu portundan alan Service'tir.
/// </summary>
internal sealed class DashboardService(IDashboardQueries dashboardQueries) : IDashboardService
{
    private const int RecentOrderCount = 5;

    public Task<DashboardResponse> GetAsync(
        CancellationToken cancellationToken = default)
    {
        return dashboardQueries.GetAsync(RecentOrderCount, cancellationToken);
    }
}
