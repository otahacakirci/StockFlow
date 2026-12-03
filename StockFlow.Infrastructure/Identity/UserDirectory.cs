using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Ports;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Infrastructure.Identity;

internal sealed class UserDirectory(ApplicationDbContext dbContext) : IUserDirectory
{
    public Task<bool> ExistsAsync(string userId, CancellationToken cancellationToken)
    {
        return dbContext.Users.AnyAsync(user => user.Id == userId, cancellationToken);
    }
}
