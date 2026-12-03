using StockFlow.Application.Dashboard;

namespace StockFlow.Application.Ports;

/// <summary>Salt-okunur dashboard sorgu portu.</summary>
public interface IDashboardQueries
{
    Task<DashboardResponse> GetAsync(int recentOrderCount, CancellationToken cancellationToken);
}
