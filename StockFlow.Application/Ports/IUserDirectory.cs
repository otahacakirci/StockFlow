namespace StockFlow.Application.Ports;

/// <summary>Kimlik altyapısındaki kullanıcıların use-case'lerin ihtiyaç duyduğu salt-okunur görünümü.</summary>
public interface IUserDirectory
{
    Task<bool> ExistsAsync(string userId, CancellationToken cancellationToken);
}
