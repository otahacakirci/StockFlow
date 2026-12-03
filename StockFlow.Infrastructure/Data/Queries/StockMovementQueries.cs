using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Ports;
using StockFlow.Application.StockMovements;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Data.Queries;

internal sealed class StockMovementQueries(ApplicationDbContext dbContext) : IStockMovementQueries
{
    public async Task<PagedItems<StockMovementResponse>> ListAsync(
        StockMovementListCriteria criteria,
        CancellationToken cancellationToken)
    {
        var movements = dbContext.StockMovements.AsNoTracking();

        if (criteria.ProductId.HasValue)
        {
            movements = movements.Where(movement =>
                movement.ProductId == criteria.ProductId.Value);
        }

        if (criteria.OrderId.HasValue)
        {
            movements = movements.Where(movement =>
                movement.OrderId == criteria.OrderId.Value);
        }

        if (criteria.Type.HasValue)
        {
            movements = movements.Where(movement =>
                movement.Type == criteria.Type.Value);
        }

        if (criteria.StartInclusiveUtc is { } startUtc)
        {
            movements = movements.Where(movement => movement.MovementDate >= startUtc);
        }

        if (criteria.EndExclusiveUtc is { } endUtc)
        {
            movements = movements.Where(movement => movement.MovementDate < endUtc);
        }

        var totalCount = await movements.CountAsync(cancellationToken);
        var page = ListPagingPolicy.Resolve(criteria.PageRequest, totalCount);

        var orderedMovements = criteria.SortOrder == StockMovementSortOrder.DateAscending
            ? movements.OrderBy(movement => movement.MovementDate).ThenBy(movement => movement.Id)
            : movements.OrderByDescending(movement => movement.MovementDate)
                .ThenByDescending(movement => movement.Id);

        var projections = await Project(orderedMovements
                .Skip(page.Offset)
                .Take(page.PageSize))
            .ToListAsync(cancellationToken);
        var items = projections.Select(ToResponse).ToList();

        return new PagedItems<StockMovementResponse>(items, page.Page, page.PageSize, totalCount, page.TotalPages);
    }

    public async Task<StockMovementResponse?> FindAsync(int stockMovementId, CancellationToken cancellationToken)
    {
        var projection = await Project(dbContext.StockMovements
                .AsNoTracking()
                .Where(movement => movement.Id == stockMovementId))
            .SingleOrDefaultAsync(cancellationToken);

        return projection is null ? null : ToResponse(projection);
    }

    private static IQueryable<StockMovementProjection> Project(IQueryable<StockMovement> movements)
    {
        return movements.Select(movement => new StockMovementProjection(
            movement.Id,
            movement.ProductId,
            movement.Product.Name,
            movement.Product.Sku,
            movement.OrderId,
            movement.Order != null ? movement.Order.OrderNumber : null,
            movement.Type,
            movement.Quantity,
            movement.Description,
            movement.MovementDate));
    }

    private static StockMovementResponse ToResponse(StockMovementProjection projection)
    {
        return new StockMovementResponse(
            projection.Id,
            projection.ProductId,
            projection.ProductName,
            projection.ProductSku,
            projection.OrderId,
            projection.OrderNumber,
            projection.Type,
            projection.Quantity,
            projection.Description,
            UtcDateTimePolicy.FromStorage(projection.MovementDate));
    }

    private sealed record StockMovementProjection(
        int Id,
        int ProductId,
        string ProductName,
        string ProductSku,
        int? OrderId,
        string? OrderNumber,
        StockMovementType Type,
        int Quantity,
        string Description,
        DateTime MovementDate);
}
