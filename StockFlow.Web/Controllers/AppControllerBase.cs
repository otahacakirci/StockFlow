using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Common;
using StockFlow.Web.Models;

namespace StockFlow.Web.Controllers;

/// <summary>
/// Kayıt controller'larının ortak 404/500/dönüş URL yardımcıları ve <c>ServiceResult → IActionResult</c> eşlemesinin
/// tek yeri (NFR-ERR-07). Form alanı bilgisi yalnız <see cref="ServiceError.Field"/>'dan okunur.
/// </summary>
public abstract class AppControllerBase(ILogger logger) : Controller
{
    protected const string SuccessMessageKey = "SuccessMessage";

    private const string DeleteViewName = "Delete";

    /// <summary>Controller'ın kendi kaydı bulunamadığında Service'in döndürdüğü kararlı hata kodu.</summary>
    protected abstract string NotFoundErrorCode { get; }

    /// <summary>Kendi kaydı bulunamadığında ortak 404 görünümünün göstereceği metin ve dönüş listesi.</summary>
    protected abstract NotFoundViewModel NotFoundPage { get; }

    /// <summary>Girdiyle düzeltilebilen ret: doğrulama hatası veya bir form alanına bağlı beklenen hata.</summary>
    protected static bool IsFormError(ServiceError? error)
    {
        return error is not null
            && (error.Category == ServiceErrorCategory.Validation || error.Field is not null);
    }

    protected bool IsNotFound(ServiceError? error)
    {
        return error?.Category == ServiceErrorCategory.NotFound
            && error.Code == NotFoundErrorCode;
    }

    /// <summary>Tek kayıt okuyan eylemlerin eşlemesi: başarı, kendi kaydının 404'ü veya güvenli 500.</summary>
    protected IActionResult MapResult<T>(
        ServiceResult<T> result,
        Func<T, IActionResult> onSuccess,
        string operation,
        int? resourceId = null)
    {
        return result.IsSuccess && result.Value is not null
            ? onSuccess(result.Value)
            : MapFailure(result.Error, operation, resourceId);
    }

    /// <summary>Eylemin kendisi ele almadığı başarısızlık: kendi kaydı yoksa 404, diğer her sonuç güvenli 500.</summary>
    protected IActionResult MapFailure(ServiceError? error, string operation, int? resourceId = null)
    {
        return IsNotFound(error)
            ? NotFoundView()
            : UnexpectedFailure(operation, error, resourceId);
    }

    /// <summary>
    /// Silme reddi: <c>BusinessRule</c> ve <c>Conflict</c> güncel kayıtla yeniden kurulan onay sayfasıdır (409);
    /// diğer sonuçlar <see cref="MapFailure"/> ile eşlenir.
    /// </summary>
    protected async Task<IActionResult> DeletionFailureAsync<T>(
        ServiceResult result,
        int resourceId,
        Func<Task<ServiceResult<T>>> reload,
        Func<T, object> toViewModel)
    {
        if (result.Error?.Category is not (ServiceErrorCategory.BusinessRule or ServiceErrorCategory.Conflict))
        {
            return MapFailure(result.Error, "delete", resourceId);
        }

        return MapResult(
            await reload(),
            current =>
            {
                AddModelErrors(result.Errors);
                Response.StatusCode = StatusCodes.Status409Conflict;
                return View(DeleteViewName, toViewModel(current));
            },
            "delete_reload",
            resourceId);
    }

    /// <summary>
    /// Form reddi (<c>ModelState</c> veya Service): aynı formu yeniden gösterecek yanıtı HTTP 400 yapar. Formdan önce
    /// çağrılır; yeniden yükleme 404, 409 veya 500 üretirse o durum geçerli olur.
    /// </summary>
    protected void RejectForm()
    {
        Response.StatusCode = StatusCodes.Status400BadRequest;
    }

    /// <summary>
    /// Service'in form reddi: bütün hataları taşıdıkları form alanına (alanı olmayanı model düzeyine) yazar ve yanıtı
    /// HTTP 400 yapar.
    /// </summary>
    protected void RejectForm(IReadOnlyList<ServiceError> errors, string? prefix = null)
    {
        foreach (var error in errors)
        {
            var key = error.Field is null
                ? string.Empty
                : prefix is null ? error.Field : $"{prefix}.{error.Field}";
            ModelState.AddModelError(key, error.Message);
        }

        RejectForm();
    }

    /// <summary>Bütün hataları form alanından bağımsız, model düzeyinde gösterir (onay sayfaları).</summary>
    protected void AddModelErrors(IReadOnlyList<ServiceError> errors)
    {
        foreach (var error in errors)
        {
            ModelState.AddModelError(string.Empty, error.Message);
        }
    }

    /// <summary>Yalnız yerel dönüş URL'sini kabul eder; aksi hâlde verilen hedefe, yoksa filtresiz listeye döner.</summary>
    protected string GetLocalReturnUrl(string? returnUrl, string? fallbackUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Url.Content(returnUrl);
        }

        return fallbackUrl ?? Url.Action("Index") ?? "/";
    }

    protected IActionResult NotFoundView()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("NotFound", NotFoundPage);
    }

    protected IActionResult UnexpectedFailure(string operation, ServiceError? error, int? resourceId = null)
    {
        logger.LogError(
            "{Controller} MVC operation {Operation} returned unexpected result {ErrorCode} for resource {ResourceId}. TraceIdentifier: {TraceIdentifier}",
            GetType().Name,
            operation,
            error?.Code ?? "web.unexpected_result",
            resourceId,
            HttpContext.TraceIdentifier);
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View("Error", ErrorViewModel.For(HttpContext));
    }
}
