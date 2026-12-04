using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.Application.Common;
using StockFlow.Web.Controllers;
using StockFlow.Web.Models;

namespace StockFlow.Tests.Controllers;

/// <summary>Merkezi <c>ServiceResult → IActionResult</c> eşlemesinin sözleşmesi (NFR-ERR-07; DB'siz).</summary>
public sealed class AppControllerBaseTests
{
    private const string OwnNotFoundCode = "probe.not_found";

    [Fact]
    public void MapResult_WhenSuccessful_UsesSuccessMapping()
    {
        var controller = CreateController();

        var actionResult = controller.Map(ServiceResult<string>.Success("value"));

        Assert.Equal("value", Assert.IsType<ViewResult>(actionResult).Model);
    }

    [Fact]
    public void MapResult_WhenOwnRecordIsMissing_ReturnsNotFoundView()
    {
        var controller = CreateController();

        var actionResult = controller.Map(ServiceResult<string>.Failure(
            Error(ServiceErrorCategory.NotFound, OwnNotFoundCode)));

        var view = Assert.IsType<ViewResult>(actionResult);
        Assert.Equal("NotFound", view.ViewName);
        Assert.Equal("probe-list", Assert.IsType<NotFoundViewModel>(view.Model).ListController);
        Assert.Equal(StatusCodes.Status404NotFound, controller.Response.StatusCode);
    }

    [Theory]
    [InlineData(ServiceErrorCategory.NotFound, "other.not_found")]
    [InlineData(ServiceErrorCategory.Validation, "probe.invalid")]
    [InlineData(ServiceErrorCategory.BusinessRule, "probe.rule")]
    [InlineData(ServiceErrorCategory.Conflict, "probe.conflict")]
    public void MapResult_WhenFailureIsUnexpected_ReturnsSafeErrorViewAndLogsContext(
        ServiceErrorCategory category,
        string code)
    {
        var logger = new MessageLogger();
        var controller = CreateController(logger);

        var actionResult = controller.Map(ServiceResult<string>.Failure(Error(category, code)));

        var view = Assert.IsType<ViewResult>(actionResult);
        Assert.Equal("Error", view.ViewName);
        Assert.Equal("probe-trace", Assert.IsType<ErrorViewModel>(view.Model).RequestId);
        Assert.Equal(StatusCodes.Status500InternalServerError, controller.Response.StatusCode);
        var message = Assert.Single(logger.Messages);
        Assert.Contains(code, message, StringComparison.Ordinal);
        Assert.Contains("probe_operation", message, StringComparison.Ordinal);
        Assert.Contains("7", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ServiceErrorCategory.Validation, null, true)]
    [InlineData(ServiceErrorCategory.NotFound, "CategoryId", true)]
    [InlineData(ServiceErrorCategory.BusinessRule, "Items", true)]
    [InlineData(ServiceErrorCategory.NotFound, null, false)]
    [InlineData(ServiceErrorCategory.BusinessRule, null, false)]
    [InlineData(ServiceErrorCategory.Conflict, null, false)]
    public void IsFormError_AcceptsValidationAndFieldBoundErrors(
        ServiceErrorCategory category,
        string? field,
        bool expected)
    {
        Assert.Equal(expected, ProbeController.IsForm(Error(category, "probe.code", field)));
    }

    [Theory]
    [InlineData(null, "Name", "Items[1].Quantity")]
    [InlineData("Input", "Input.Name", "Input.Items[1].Quantity")]
    public void RejectForm_WritesEveryErrorUnderItsFieldAndSetsBadRequest(string? prefix, string nameKey, string itemKey)
    {
        var controller = CreateController();

        controller.Reject(
            [
                Error(ServiceErrorCategory.Validation, "probe.name", "Name"),
                Error(ServiceErrorCategory.Validation, "probe.item", "Items[1].Quantity"),
                Error(ServiceErrorCategory.Validation, "probe.input")
            ],
            prefix);

        Assert.Equal(StatusCodes.Status400BadRequest, controller.Response.StatusCode);
        Assert.Equal(3, controller.ModelState.ErrorCount);
        Assert.Equal("probe.name", Assert.Single(controller.ModelState[nameKey]!.Errors).ErrorMessage);
        Assert.Equal("probe.item", Assert.Single(controller.ModelState[itemKey]!.Errors).ErrorMessage);
        Assert.Equal("probe.input", Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage);
    }

    [Fact]
    public void RejectForm_WithoutServiceErrors_OnlySetsBadRequest()
    {
        var controller = CreateController();
        controller.ModelState.AddModelError("Name", "binding");

        controller.Reject();

        Assert.Equal(StatusCodes.Status400BadRequest, controller.Response.StatusCode);
        Assert.Equal(1, controller.ModelState.ErrorCount);
    }

    [Theory]
    [InlineData(ServiceErrorCategory.BusinessRule)]
    [InlineData(ServiceErrorCategory.Conflict)]
    public async Task DeletionFailure_WhenRejected_ReloadsConfirmationWithEveryErrorAndConflictStatus(
        ServiceErrorCategory category)
    {
        var controller = CreateController();
        var result = ServiceResult.Failure([Error(category, "probe.first"), Error(category, "probe.second")]);

        var actionResult = await controller.DeletionFailure(result, ServiceResult<string>.Success("current"));

        var view = Assert.IsType<ViewResult>(actionResult);
        Assert.Equal("Delete", view.ViewName);
        Assert.Equal("current", view.Model);
        Assert.Equal(StatusCodes.Status409Conflict, controller.Response.StatusCode);
        Assert.Equal(
            ["probe.first", "probe.second"],
            controller.ModelState[string.Empty]!.Errors.Select(error => error.ErrorMessage));
    }

    [Theory]
    [InlineData(ServiceErrorCategory.NotFound, OwnNotFoundCode, StatusCodes.Status404NotFound)]
    [InlineData(ServiceErrorCategory.Validation, "probe.invalid", StatusCodes.Status500InternalServerError)]
    public async Task DeletionFailure_WhenNotARejection_DoesNotReload(
        ServiceErrorCategory category,
        string code,
        int expectedStatusCode)
    {
        var controller = CreateController();

        await controller.DeletionFailure(ServiceResult.Failure(Error(category, code)), reloaded: null);

        Assert.Equal(expectedStatusCode, controller.Response.StatusCode);
    }

    [Fact]
    public async Task DeletionFailure_WhenRecordDisappearsDuringReload_ReturnsNotFoundView()
    {
        var controller = CreateController();

        var actionResult = await controller.DeletionFailure(
            ServiceResult.Failure(Error(ServiceErrorCategory.BusinessRule, "probe.rule")),
            ServiceResult<string>.Failure(Error(ServiceErrorCategory.NotFound, OwnNotFoundCode)));

        Assert.Equal("NotFound", Assert.IsType<ViewResult>(actionResult).ViewName);
        Assert.Equal(StatusCodes.Status404NotFound, controller.Response.StatusCode);
    }

    [Theory]
    [InlineData("/Probe/Details/3", null, "/Probe/Details/3")]
    [InlineData("https://example.com/Probe", null, "/Probe")]
    [InlineData("//example.com/Probe", "/Probe/Details/3", "/Probe/Details/3")]
    [InlineData(null, null, "/Probe")]
    public void GetLocalReturnUrl_AcceptsOnlyLocalTargets(string? returnUrl, string? fallbackUrl, string expected)
    {
        Assert.Equal(expected, CreateController().ReturnUrl(returnUrl, fallbackUrl));
    }

    private static ServiceError Error(ServiceErrorCategory category, string code, string? field = null)
    {
        return new ServiceError(category, code, code, field);
    }

    private static ProbeController CreateController(ILogger? logger = null)
    {
        return new ProbeController(logger ?? NullLogger.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { TraceIdentifier = "probe-trace" }
            },
            Url = new TestUrlHelper("/Probe")
        };
    }

    private sealed class ProbeController(ILogger logger) : AppControllerBase(logger)
    {
        protected override string NotFoundErrorCode => OwnNotFoundCode;

        protected override NotFoundViewModel NotFoundPage =>
            new("title", "heading", "description", "probe-list", "link");

        public static bool IsForm(ServiceError error) => IsFormError(error);

        public IActionResult Map(ServiceResult<string> result) =>
            MapResult(result, value => View((object)value), "probe_operation", 7);

        public void Reject() => RejectForm();

        public void Reject(IReadOnlyList<ServiceError> errors, string? prefix) => RejectForm(errors, prefix);

        // reloaded null ise yeniden yükleme beklenmez; çağrılırsa test başarısız olur.
        public Task<IActionResult> DeletionFailure(ServiceResult result, ServiceResult<string>? reloaded) =>
            DeletionFailureAsync(
                result,
                7,
                () => reloaded is null
                    ? throw new InvalidOperationException("Beklenmeyen yeniden yükleme.")
                    : Task.FromResult(reloaded),
                value => value);

        public string ReturnUrl(string? returnUrl, string? fallbackUrl) => GetLocalReturnUrl(returnUrl, fallbackUrl);
    }

    private sealed class MessageLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}
