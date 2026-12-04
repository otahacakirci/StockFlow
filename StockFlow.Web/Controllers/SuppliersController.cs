using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Security;
using StockFlow.Application.Suppliers;
using StockFlow.Web.Mapping;
using StockFlow.Web.Models;
using StockFlow.Web.ViewModels.Suppliers;

namespace StockFlow.Web.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public sealed class SuppliersController(
    ISupplierService supplierService,
    ILogger<SuppliersController> logger) : AppControllerBase(logger)
{
    protected override string NotFoundErrorCode => SupplierServiceErrorCodes.SupplierNotFound;

    protected override NotFoundViewModel NotFoundPage => new(
        "Tedarikçi bulunamadı",
        "Aradığınız tedarikçi mevcut değil",
        "Tedarikçi silinmiş olabilir veya bağlantı artık geçerli değildir.",
        "Suppliers",
        "Tedarikçi listesine dön");

    [HttpGet]
    public async Task<IActionResult> Index(
        SupplierListQueryModel query,
        CancellationToken cancellationToken)
    {
        var list = await supplierService.GetListAsync(query.ToRequest(), cancellationToken);

        return View(list.ToViewModel());
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await supplierService.GetByIdAsync(id, cancellationToken),
            supplier => View(supplier.ToViewModel()),
            "details",
            id);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new SupplierInputModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        SupplierInputModel input,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            RejectForm();
            return View(input);
        }

        var result = await supplierService.CreateAsync(input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Tedarikçi başarıyla oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id = result.Value.Id });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors);
            return View(input);
        }

        return UnexpectedFailure("create", result.Error);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(
        int id,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await supplierService.GetByIdAsync(id, cancellationToken),
            supplier => View(new SupplierEditPageViewModel(
                supplier.Id,
                new SupplierInputModel
                {
                    CompanyName = supplier.CompanyName,
                    Email = supplier.Email,
                    Phone = supplier.Phone,
                    Address = supplier.Address
                },
                GetLocalReturnUrl(returnUrl))),
            "edit",
            id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        string? returnUrl,
        [Bind(Prefix = nameof(SupplierEditPageViewModel.Input))] SupplierInputModel input,
        CancellationToken cancellationToken)
    {
        var page = new SupplierEditPageViewModel(
            id,
            input,
            GetLocalReturnUrl(returnUrl));

        if (!ModelState.IsValid)
        {
            RejectForm();
            return View(page);
        }

        var result = await supplierService.UpdateAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Tedarikçi başarıyla güncellendi.";
            return RedirectToAction(nameof(Details), new { id = result.Value.Id });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors, nameof(SupplierEditPageViewModel.Input));
            return View(page);
        }

        return MapFailure(result.Error, "update", id);
    }

    [HttpGet]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await supplierService.GetByIdAsync(id, cancellationToken),
            supplier => View(supplier.ToViewModel()),
            "delete_confirmation",
            id);
    }

    [HttpPost]
    [ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await supplierService.DeleteAsync(id, cancellationToken);

        if (result.IsSuccess)
        {
            TempData[SuccessMessageKey] = "Tedarikçi başarıyla silindi.";
            return RedirectToAction(nameof(Index));
        }

        return await DeletionFailureAsync(
            result,
            id,
            () => supplierService.GetByIdAsync(id, cancellationToken),
            supplier => supplier.ToViewModel());
    }
}
