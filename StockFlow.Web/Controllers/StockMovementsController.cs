using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Common;
using StockFlow.Application.Security;
using StockFlow.Application.StockMovements;
using StockFlow.Web.Mapping;
using StockFlow.Web.Models;
using StockFlow.Web.ViewModels.StockMovements;

namespace StockFlow.Web.Controllers;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Employee)]
public sealed class StockMovementsController(
    IStockMovementQueryService stockMovementQueryService,
    ILogger<StockMovementsController> logger) : AppControllerBase(logger)
{
    protected override string NotFoundErrorCode => StockMovementQueryServiceErrorCodes.StockMovementNotFound;

    protected override NotFoundViewModel NotFoundPage => new(
        "Stok hareketi bulunamadı",
        "Aradığınız stok hareketi mevcut değil",
        "Hareket kaydı silinmiş olabilir veya bağlantı artık geçerli değildir.",
        "StockMovements",
        "Stok hareketi listesine dön");

    [HttpGet]
    public async Task<IActionResult> Index(
        StockMovementListQueryModel query,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View(ToPageViewModel(query));
        }

        var result = await stockMovementQueryService.GetListAsync(query.ToRequest(), cancellationToken);
        if (result.IsSuccess && result.Value is not null)
        {
            return View(ToPageViewModel(result.Value.ToViewModel()));
        }

        if (IsFormError(result.Error))
        {
            AddModelErrors(result.Errors);
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View(ToPageViewModel(query));
        }

        return UnexpectedFailure("list", result.Error);
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await stockMovementQueryService.GetByIdAsync(id, cancellationToken),
            movement => View(movement.ToViewModel()),
            "details",
            id);
    }

    private static StockMovementListPageViewModel ToPageViewModel(
        StockMovementListQueryModel query)
    {
        return new StockMovementListPageViewModel(
            query.ProductId,
            query.OrderId,
            query.Type,
            query.StartDate,
            query.EndDate,
            query.SortOrder,
            query.PageSize,
            Results: null);
    }

    private static StockMovementListPageViewModel ToPageViewModel(
        StockMovementListViewModel results)
    {
        return new StockMovementListPageViewModel(
            results.ProductId,
            results.OrderId,
            results.Type,
            results.StartDate,
            results.EndDate,
            results.SortOrder,
            results.PageSize,
            results);
    }
}
