using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Customers;
using StockFlow.Application.Security;
using StockFlow.Web.Mapping;
using StockFlow.Web.Models;
using StockFlow.Web.ViewModels.Customers;

namespace StockFlow.Web.Controllers;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Employee)]
public sealed class CustomersController(
    ICustomerService customerService,
    ILogger<CustomersController> logger) : AppControllerBase(logger)
{
    protected override string NotFoundErrorCode => CustomerServiceErrorCodes.CustomerNotFound;

    protected override NotFoundViewModel NotFoundPage => new(
        "Müşteri bulunamadı",
        "Aradığınız müşteri mevcut değil",
        "Müşteri silinmiş olabilir veya bağlantı artık geçerli değildir.",
        "Customers",
        "Müşteri listesine dön");

    [HttpGet]
    public async Task<IActionResult> Index(
        CustomerListQueryModel query,
        CancellationToken cancellationToken)
    {
        var list = await customerService.GetListAsync(query.ToRequest(), cancellationToken);

        return View(list.ToViewModel());
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await customerService.GetByIdAsync(id, cancellationToken),
            customer => View(customer.ToViewModel()),
            "details",
            id);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new CustomerInputModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        CustomerInputModel input,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            RejectForm();
            return View(input);
        }

        var result = await customerService.CreateAsync(input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Müşteri başarıyla oluşturuldu.";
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
            await customerService.GetByIdAsync(id, cancellationToken),
            customer => View(new CustomerEditPageViewModel(
                customer.Id,
                new CustomerInputModel
                {
                    Name = customer.Name,
                    Email = customer.Email,
                    Phone = customer.Phone,
                    Address = customer.Address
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
        [Bind(Prefix = nameof(CustomerEditPageViewModel.Input))] CustomerInputModel input,
        CancellationToken cancellationToken)
    {
        var page = new CustomerEditPageViewModel(
            id,
            input,
            GetLocalReturnUrl(returnUrl));

        if (!ModelState.IsValid)
        {
            RejectForm();
            return View(page);
        }

        var result = await customerService.UpdateAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Müşteri başarıyla güncellendi.";
            return RedirectToAction(nameof(Details), new { id = result.Value.Id });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors, nameof(CustomerEditPageViewModel.Input));
            return View(page);
        }

        return MapFailure(result.Error, "update", id);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await customerService.GetByIdAsync(id, cancellationToken),
            customer => View(customer.ToViewModel()),
            "delete_confirmation",
            id);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ActionName(nameof(Delete))]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await customerService.DeleteAsync(id, cancellationToken);

        if (result.IsSuccess)
        {
            TempData[SuccessMessageKey] = "Müşteri başarıyla silindi.";
            return RedirectToAction(nameof(Index));
        }

        return await DeletionFailureAsync(
            result,
            id,
            () => customerService.GetByIdAsync(id, cancellationToken),
            customer => customer.ToViewModel());
    }
}
