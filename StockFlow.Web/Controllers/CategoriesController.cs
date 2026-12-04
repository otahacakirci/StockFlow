using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Categories;
using StockFlow.Application.Security;
using StockFlow.Web.Mapping;
using StockFlow.Web.Models;
using StockFlow.Web.ViewModels.Categories;

namespace StockFlow.Web.Controllers;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Employee)]
public sealed class CategoriesController(
    ICategoryService categoryService,
    ILogger<CategoriesController> logger) : AppControllerBase(logger)
{
    protected override string NotFoundErrorCode => CategoryServiceErrorCodes.CategoryNotFound;

    protected override NotFoundViewModel NotFoundPage => new(
        "Kategori bulunamadı",
        "Aradığınız kategori mevcut değil",
        "Kategori silinmiş olabilir veya bağlantı artık geçerli değildir.",
        "Categories",
        "Kategori listesine dön");

    [HttpGet]
    public async Task<IActionResult> Index(
        CategoryListQueryModel query,
        CancellationToken cancellationToken)
    {
        var list = await categoryService.GetListAsync(query.ToRequest(), cancellationToken);

        return View(list.ToViewModel());
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await categoryService.GetByIdAsync(id, cancellationToken),
            category => View(category.ToViewModel()),
            "details",
            id);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public IActionResult Create()
    {
        return View(new CategoryInputModel());
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        CategoryInputModel input,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            RejectForm();
            return View(input);
        }

        var result = await categoryService.CreateAsync(input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Kategori başarıyla oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id = result.Value.Id });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors);
            return View(input);
        }

        return UnexpectedFailure("create", result.Error);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(
        int id,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await categoryService.GetByIdAsync(id, cancellationToken),
            category => View(new CategoryEditPageViewModel(
                category.Id,
                new CategoryInputModel { Name = category.Name },
                GetLocalReturnUrl(returnUrl))),
            "edit",
            id);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        string? returnUrl,
        [Bind(Prefix = nameof(CategoryEditPageViewModel.Input))] CategoryInputModel input,
        CancellationToken cancellationToken)
    {
        var page = new CategoryEditPageViewModel(
            id,
            input,
            GetLocalReturnUrl(returnUrl));

        if (!ModelState.IsValid)
        {
            RejectForm();
            return View(page);
        }

        var result = await categoryService.UpdateAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Kategori başarıyla güncellendi.";
            return RedirectToAction(nameof(Details), new { id = result.Value.Id });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors, nameof(CategoryEditPageViewModel.Input));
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
            await categoryService.GetByIdAsync(id, cancellationToken),
            category => View(category.ToViewModel()),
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
        var result = await categoryService.DeleteAsync(id, cancellationToken);

        if (result.IsSuccess)
        {
            TempData[SuccessMessageKey] = "Kategori başarıyla silindi.";
            return RedirectToAction(nameof(Index));
        }

        return await DeletionFailureAsync(
            result,
            id,
            () => categoryService.GetByIdAsync(id, cancellationToken),
            category => category.ToViewModel());
    }
}
