using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Categories;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Security;
using StockFlow.Web.Mapping;
using StockFlow.Web.Models;
using StockFlow.Web.ViewModels.Products;

namespace StockFlow.Web.Controllers;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.Employee)]
public sealed class ProductsController(
    IProductService productService,
    ICategoryService categoryService,
    ILogger<ProductsController> logger) : AppControllerBase(logger)
{
    protected override string NotFoundErrorCode => ProductServiceErrorCodes.ProductNotFound;

    protected override NotFoundViewModel NotFoundPage => new(
        "Ürün bulunamadı",
        "Aradığınız ürün mevcut değil",
        "Ürün silinmiş olabilir veya bağlantı artık geçerli değildir.",
        "Products",
        "Ürün listesine dön");

    [HttpGet]
    public async Task<IActionResult> Index(
        ProductListQueryModel query,
        CancellationToken cancellationToken)
    {
        var products = await productService.GetListAsync(query.ToRequest(), cancellationToken);
        var categories = await categoryService.GetSelectionOptionsAsync(cancellationToken);

        return View(new ProductListPageViewModel(
            products.ToViewModel(),
            categories.ToViewModels()));
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        return MapResult(
            await productService.GetByIdAsync(id, cancellationToken),
            product => View(product.ToViewModel()),
            "details",
            id);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        return await CreateFormViewAsync(new ProductCreateInputModel(), cancellationToken);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind(Prefix = nameof(ProductCreatePageViewModel.Input))] ProductCreateInputModel input,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            RejectForm();
            return await CreateFormViewAsync(input, cancellationToken);
        }

        var result = await productService.CreateAsync(input.ToRequest(), cancellationToken);

        if (result.IsSuccess && result.Value is not null)
        {
            TempData[SuccessMessageKey] = "Ürün başarıyla oluşturuldu.";
            return RedirectToAction(nameof(Details), new { id = result.Value.Id });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors, nameof(ProductCreatePageViewModel.Input));
            return await CreateFormViewAsync(input, cancellationToken);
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
        var result = await productService.GetByIdAsync(id, cancellationToken);

        if (!result.IsSuccess || result.Value is null)
        {
            return MapFailure(result.Error, "edit", id);
        }

        return await EditFormViewAsync(
            result.Value,
            result.Value.ToInputModel(),
            GetLocalReturnUrl(returnUrl),
            cancellationToken);
    }

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        string? returnUrl,
        [Bind(Prefix = nameof(ProductEditPageViewModel.Input))] ProductUpdateInputModel input,
        CancellationToken cancellationToken)
    {
        var safeReturnUrl = GetLocalReturnUrl(returnUrl);

        if (!ModelState.IsValid)
        {
            RejectForm();
            return await ReloadEditFormAsync(id, input, safeReturnUrl, cancellationToken);
        }

        var result = await productService.UpdateAsync(id, input.ToRequest(), cancellationToken);

        if (result.IsSuccess)
        {
            TempData[SuccessMessageKey] = "Ürün başarıyla güncellendi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (IsFormError(result.Error))
        {
            RejectForm(result.Errors, nameof(ProductEditPageViewModel.Input));
            return await ReloadEditFormAsync(id, input, safeReturnUrl, cancellationToken);
        }

        if (result.Error?.Category == ServiceErrorCategory.Conflict)
        {
            // DEC-019: girilen değerler korunur, güncel değerler gösterilir ve token güncellenir; bilinçli ikinci
            // gönderim güncel kaydın üzerine yazar.
            AddModelErrors(result.Errors);
            Response.StatusCode = StatusCodes.Status409Conflict;
            return await ReloadEditFormAsync(id, input, safeReturnUrl, cancellationToken, showCurrentVersion: true);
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
            await productService.GetByIdAsync(id, cancellationToken),
            product => View(product.ToViewModel()),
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
        var result = await productService.DeleteAsync(id, cancellationToken);

        if (result.IsSuccess)
        {
            TempData[SuccessMessageKey] = "Ürün başarıyla silindi.";
            return RedirectToAction(nameof(Index));
        }

        return await DeletionFailureAsync(
            result,
            id,
            () => productService.GetByIdAsync(id, cancellationToken),
            product => product.ToViewModel());
    }

    private async Task<IActionResult> CreateFormViewAsync(
        ProductCreateInputModel input,
        CancellationToken cancellationToken)
    {
        var categories = await categoryService.GetSelectionOptionsAsync(cancellationToken);

        return View(nameof(Create), new ProductCreatePageViewModel(input, categories.ToViewModels()));
    }

    // Form reddinde gönderilen token korunur; çakışmada güncel token ve güncel değerler forma konur (DEC-019).
    private async Task<IActionResult> ReloadEditFormAsync(
        int productId,
        ProductUpdateInputModel input,
        string returnUrl,
        CancellationToken cancellationToken,
        bool showCurrentVersion = false)
    {
        var result = await productService.GetByIdAsync(productId, cancellationToken);
        if (!result.IsSuccess || result.Value is null)
        {
            return MapFailure(result.Error, "edit_reload", productId);
        }

        ProductViewModel? conflictingProduct = null;
        if (showCurrentVersion)
        {
            input.RowVersion = result.Value.RowVersion;
            ModelState.Remove(nameof(ProductEditPageViewModel.Input) + "." + nameof(ProductUpdateInputModel.RowVersion));
            conflictingProduct = result.Value.ToViewModel();
        }

        return await EditFormViewAsync(result.Value, input, returnUrl, cancellationToken, conflictingProduct);
    }

    private async Task<IActionResult> EditFormViewAsync(
        ProductResponse product,
        ProductUpdateInputModel input,
        string returnUrl,
        CancellationToken cancellationToken,
        ProductViewModel? conflictingProduct = null)
    {
        var categories = await categoryService.GetSelectionOptionsAsync(cancellationToken);

        return View(nameof(Edit), new ProductEditPageViewModel(
            product.Id,
            product.StockQuantity,
            input,
            categories.ToViewModels(),
            returnUrl,
            conflictingProduct));
    }
}
