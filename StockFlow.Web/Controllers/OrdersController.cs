using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Application.Security;
using StockFlow.Domain.Entities;
using StockFlow.Web.Mapping;
using StockFlow.Web.Models;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Web.Controllers;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Employee)]
public sealed class OrdersController(
    IOrderQueryService orderQueryService,
    IOrderService orderService,
    ILogger<OrdersController> logger) : AppControllerBase(logger)
{
    private const string FormPrefix = nameof(OrderDraftFormPageViewModel.Input);

    protected override string NotFoundErrorCode => OrderServiceErrorCodes.OrderNotFound;

    protected override NotFoundViewModel NotFoundPage => new(
        "Sipariş bulunamadı",
        "Aradığınız sipariş mevcut değil",
        "Sipariş silinmiş olabilir veya bağlantı artık geçerli değildir.",
        "Orders",
        "Sipariş listesine dön");

    [HttpGet]
    public async Task<IActionResult> Index(
        OrderListQueryModel query,
        CancellationToken cancellationToken)
    {
        var orders = await orderQueryService.GetListAsync(query.ToRequest(), cancellationToken);

        return View(orders.ToViewModel());
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await orderQueryService.GetByIdAsync(id, cancellationToken),
            order => View(order.ToViewModel()),
            "details",
            id);
    }

    [HttpGet]
    public async Task<IActionResult> Create(
        OrderType? type,
        CancellationToken cancellationToken)
    {
        var requestedType = type is { } candidate && Enum.IsDefined(candidate)
            ? candidate
            : OrderType.Sale;
        var input = new OrderDraftInputModel
        {
            Type = requestedType,
            Items = [new OrderItemInputModel { Quantity = 1 }]
        };

        return await CreateFormViewAsync(input, selectAvailableType: true, cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind(Prefix = nameof(OrderDraftFormPageViewModel.Input))] OrderDraftInputModel input,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            RejectForm();
            return await CreateFormViewAsync(input, selectAvailableType: false, cancellationToken);
        }

        var createdByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var result = await orderService.CreateDraftAsync(
            input.ToRequest(),
            createdByUserId,
            cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Taslak sipariş başarıyla oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id = result.Value.OrderId });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors, FormPrefix);
            return await CreateFormViewAsync(input, selectAvailableType: false, cancellationToken);
        }

        return UnexpectedFailure("create", result.Error);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(
        int id,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        var result = await orderQueryService.GetDraftForEditAsync(id, cancellationToken);

        if (!result.IsSuccess || result.Value is null)
        {
            return await DraftLoadFailureAsync(id, result.Error, "edit", cancellationToken);
        }

        return await EditFormViewAsync(
            result.Value,
            result.Value.ToInputModel(),
            GetDraftReturnUrl(returnUrl, id),
            cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        string? returnUrl,
        [Bind(Prefix = nameof(OrderDraftFormPageViewModel.Input))] OrderDraftInputModel input,
        CancellationToken cancellationToken)
    {
        var safeReturnUrl = GetDraftReturnUrl(returnUrl, id);

        if (!ModelState.IsValid)
        {
            RejectForm();
            return await ReloadEditFormAsync(id, input, safeReturnUrl, cancellationToken);
        }

        var result = await orderService.UpdateDraftAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Taslak sipariş başarıyla güncellendi.";
            return RedirectToAction(nameof(Details), new { id = result.Value.OrderId });
        }

        if (IsOrderNotDraft(result.Error))
        {
            return await DraftConflictAsync(id, result.Error!, "update_conflict", cancellationToken);
        }

        if (result.Error?.Category == ServiceErrorCategory.Conflict)
        {
            return await EditConflictAsync(id, input, result.Errors, safeReturnUrl, cancellationToken);
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors, FormPrefix);
            return await ReloadEditFormAsync(id, input, safeReturnUrl, cancellationToken);
        }

        return MapFailure(result.Error, "update", id);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public Task<IActionResult> Confirm(
        int id,
        CancellationToken cancellationToken)
    {
        return DraftActionViewAsync(nameof(Confirm), id, cancellationToken);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ActionName(nameof(Confirm))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmConfirmed(
        int id,
        OrderDraftActionInputModel input,
        CancellationToken cancellationToken)
    {
        var result = await orderService.ConfirmDraftAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Sipariş başarıyla onaylandı.";
            return RedirectToAction(nameof(Details), new { id = result.Value.OrderId });
        }

        return await DraftActionFailureAsync(nameof(Confirm), id, result.Errors, "confirm", cancellationToken);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public Task<IActionResult> Cancel(
        int id,
        CancellationToken cancellationToken)
    {
        return DraftActionViewAsync(nameof(Cancel), id, cancellationToken);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ActionName(nameof(Cancel))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelConfirmed(
        int id,
        OrderDraftActionInputModel input,
        CancellationToken cancellationToken)
    {
        var result = await orderService.CancelDraftAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Sipariş başarıyla iptal edildi.";
            return RedirectToAction(nameof(Details), new { id = result.Value.OrderId });
        }

        return await DraftActionFailureAsync(nameof(Cancel), id, result.Errors, "cancel", cancellationToken);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        return DraftActionViewAsync(nameof(Delete), id, cancellationToken);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(
        int id,
        OrderDraftActionInputModel input,
        CancellationToken cancellationToken)
    {
        var result = await orderService.DeleteDraftAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess)
        {
            TempData[SuccessMessageKey] = "Taslak sipariş başarıyla silindi.";
            return RedirectToAction(nameof(Index));
        }

        return await DraftActionFailureAsync(nameof(Delete), id, result.Errors, "delete", cancellationToken);
    }

    private async Task<IActionResult> DraftActionViewAsync(
        string viewName,
        int orderId,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await orderQueryService.GetByIdAsync(orderId, cancellationToken),
            order =>
            {
                if (order.Status == OrderStatus.Draft)
                {
                    return View(viewName, order.ToViewModel());
                }

                ModelState.AddModelError(string.Empty, "Bu işlem yalnızca taslak siparişlerde yapılabilir.");
                Response.StatusCode = StatusCodes.Status409Conflict;
                return View(nameof(Details), order.ToViewModel());
            },
            viewName.ToLowerInvariant() + "_confirmation",
            orderId);
    }

    private async Task<IActionResult> DraftActionFailureAsync(
        string viewName,
        int orderId,
        IReadOnlyList<ServiceError> errors,
        string operation,
        CancellationToken cancellationToken)
    {
        var error = errors.Count > 0 ? errors[0] : null;
        if (error?.Category == ServiceErrorCategory.NotFound)
        {
            return NotFoundView();
        }

        if (IsOrderNotDraft(error))
        {
            return await DraftConflictAsync(orderId, error!, operation + "_conflict", cancellationToken);
        }

        if (error?.Category is not (
            ServiceErrorCategory.Validation
            or ServiceErrorCategory.BusinessRule
            or ServiceErrorCategory.Conflict))
        {
            return UnexpectedFailure(operation, error, orderId);
        }

        return MapResult(
            await orderQueryService.GetByIdAsync(orderId, cancellationToken),
            order =>
            {
                AddModelErrors(errors);
                Response.StatusCode = error.Category == ServiceErrorCategory.Validation
                    ? StatusCodes.Status400BadRequest
                    : StatusCodes.Status409Conflict;

                // Çakışmadan sonra sipariş artık Draft değilse eylem sayfası yerine güncel detay gösterilir.
                var resultViewName = error.Category == ServiceErrorCategory.Conflict
                    && order.Status != OrderStatus.Draft
                        ? nameof(Details)
                        : viewName;
                return View(resultViewName, order.ToViewModel());
            },
            operation + "_reload",
            orderId);
    }

    private async Task<IActionResult> CreateFormViewAsync(
        OrderDraftInputModel input,
        bool selectAvailableType,
        CancellationToken cancellationToken)
    {
        var options = await orderQueryService.GetDraftFormOptionsAsync(cancellationToken);
        if (selectAvailableType)
        {
            SelectAvailableType(input, options);
        }

        return DraftFormView(
            nameof(Create),
            input,
            orderId: null,
            orderNumber: null,
            currentTotalAmount: null,
            GetLocalReturnUrl(returnUrl: null),
            options);
    }

    private async Task<IActionResult> EditFormViewAsync(
        OrderDraftEditResponse draft,
        OrderDraftInputModel input,
        string returnUrl,
        CancellationToken cancellationToken)
    {
        var options = await orderQueryService.GetDraftFormOptionsAsync(cancellationToken);

        return DraftFormView(nameof(Edit), input, draft.Id, draft.OrderNumber, draft.TotalAmount, returnUrl, options);
    }

    // DEC-019: sipariş hâlâ Draft ise girilen değerler korunur, güncel taraf ve kalemler gösterilir ve token güncellenir;
    // bilinçli ikinci gönderim üzerine yazar. Sipariş artık Draft değilse güncel Details gösterilir.
    private async Task<IActionResult> EditConflictAsync(
        int orderId,
        OrderDraftInputModel input,
        IReadOnlyList<ServiceError> errors,
        string returnUrl,
        CancellationToken cancellationToken)
    {
        var result = await orderQueryService.GetByIdAsync(orderId, cancellationToken);
        if (!result.IsSuccess || result.Value is null)
        {
            return MapFailure(result.Error, "update_conflict_reload", orderId);
        }

        var order = result.Value.ToViewModel();
        AddModelErrors(errors);
        Response.StatusCode = StatusCodes.Status409Conflict;
        if (order.Status != OrderStatus.Draft)
        {
            return View(nameof(Details), order);
        }

        input.RowVersion = order.RowVersion;
        ModelState.Remove(FormPrefix + "." + nameof(OrderDraftInputModel.RowVersion));
        var options = await orderQueryService.GetDraftFormOptionsAsync(cancellationToken);
        return DraftFormView(
            nameof(Edit),
            input,
            order.Id,
            order.OrderNumber,
            order.TotalAmount,
            returnUrl,
            options,
            order);
    }

    private async Task<IActionResult> ReloadEditFormAsync(
        int orderId,
        OrderDraftInputModel input,
        string returnUrl,
        CancellationToken cancellationToken)
    {
        var result = await orderQueryService.GetDraftForEditAsync(orderId, cancellationToken);
        if (!result.IsSuccess || result.Value is null)
        {
            return await DraftLoadFailureAsync(orderId, result.Error, "edit_reload", cancellationToken);
        }

        return await EditFormViewAsync(result.Value, input, returnUrl, cancellationToken);
    }

    private ViewResult DraftFormView(
        string viewName,
        OrderDraftInputModel input,
        int? orderId,
        string? orderNumber,
        decimal? currentTotalAmount,
        string returnUrl,
        OrderDraftFormOptionsResponse options,
        OrderDetailViewModel? conflictingOrder = null)
    {
        if (input.Items is null || input.Items.Count == 0)
        {
            input.Items = [new OrderItemInputModel { Quantity = 1 }];
        }

        return View(viewName, new OrderDraftFormPageViewModel(
            orderId,
            orderNumber,
            currentTotalAmount,
            input,
            options.Customers.ToViewModels(),
            options.Suppliers.ToViewModels(),
            options.Products.ToViewModels(),
            returnUrl,
            conflictingOrder));
    }

    private async Task<IActionResult> DraftLoadFailureAsync(
        int orderId,
        ServiceError? error,
        string operation,
        CancellationToken cancellationToken)
    {
        return IsOrderNotDraft(error)
            ? await DraftConflictAsync(orderId, error!, operation + "_conflict", cancellationToken)
            : MapFailure(error, operation, orderId);
    }

    private async Task<IActionResult> DraftConflictAsync(
        int orderId,
        ServiceError error,
        string operation,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await orderQueryService.GetByIdAsync(orderId, cancellationToken),
            order =>
            {
                ModelState.AddModelError(string.Empty, error.Message);
                Response.StatusCode = StatusCodes.Status409Conflict;
                return View(nameof(Details), order.ToViewModel());
            },
            operation + "_details",
            orderId);
    }

    private string GetDraftReturnUrl(string? returnUrl, int orderId)
    {
        return GetLocalReturnUrl(returnUrl, Url.Action(nameof(Details), new { id = orderId }));
    }

    // Seçili türün tarafı hiç yokken diğer türün tarafı varsa yeni form o türle açılır.
    private static void SelectAvailableType(OrderDraftInputModel input, OrderDraftFormOptionsResponse options)
    {
        if (input.Type == OrderType.Sale && options.Customers.Count == 0 && options.Suppliers.Count > 0)
        {
            input.Type = OrderType.Purchase;
        }
        else if (input.Type == OrderType.Purchase && options.Suppliers.Count == 0 && options.Customers.Count > 0)
        {
            input.Type = OrderType.Sale;
        }
    }

    private static bool IsOrderNotDraft(ServiceError? error)
    {
        return error?.Category == ServiceErrorCategory.BusinessRule
            && error.Code == OrderServiceErrorCodes.OrderNotDraft;
    }
}
