using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Common;
using StockFlow.Application.Customers;
using StockFlow.Application.Orders;
using StockFlow.Application.Products;
using StockFlow.Application.Suppliers;
using StockFlow.Domain.Entities;
using StockFlow.Web.Controllers;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Tests.Controllers;

/// <summary>
/// Ortak tabanın dışında kalan, controller'a özgü sonuç → görünüm dalları (DB'siz). Ortak eşleme
/// <see cref="AppControllerBaseTests"/> ile, kullanıcı akışları <c>Integration</c> testleriyle kanıtlanır.
/// </summary>
public sealed class ControllerFailureMappingTests
{
    private const string Message = "Güvenli sipariş işlem mesajı.";

    // Tek kaydı okuyan veya yazan her eylem; sipariş onay/iptal/silme gönderimleri aşağıdaki tablodadır.
    public static TheoryData<Type, string, string> SingleRecordActions()
    {
        var data = new TheoryData<Type, string, string>();
        foreach (var endpoint in ControllerAccessMatrix.Endpoints.Where(endpoint =>
                     endpoint.Method is "Details" or "Edit" or "Delete" or "Confirm" or "Cancel"
                     || (endpoint.Method == "Create" && endpoint.Verb == ControllerAccessMatrix.Post)
                     || (endpoint.Method == "DeleteConfirmed" && endpoint.Controller != typeof(OrdersController))
                     || (endpoint.Method == "Index" && endpoint.Controller == typeof(StockMovementsController))))
        {
            data.Add(endpoint.Controller, endpoint.Method, endpoint.Verb);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SingleRecordActions))]
    public async Task Action_WhenServiceReturnsUnexpectedFailure_ReturnsSafeErrorView(
        Type controllerType,
        string method,
        string verb)
    {
        var error = new ServiceError(ServiceErrorCategory.NotFound, "other.not_found", "Kullanıcıya taşınmayan ayrıntı.");
        var controller = ControllerTestContext.Create(
            controllerType,
            contract => ServiceStub.Create(contract, (call, _) => FailedTask(call.ReturnType, error)));

        var result = await ControllerTestContext.InvokeAsync(
            controller,
            ControllerAccessMatrix.Find(controllerType, method, verb));

        Assert.Equal("Error", Assert.IsType<ViewResult>(result).ViewName);
        Assert.Equal(StatusCodes.Status500InternalServerError, controller.Response.StatusCode);
        Assert.True(controller.ModelState.IsValid);
    }

    // Ürün ve sipariş formlarının Service reddi gerçek pipeline'dadır (MvcFormRejectionTests). Bu üç alanda ViewModel
    // kuralları Service retlerini önceden yakaladığından alan öneki yalnız stub ile kanıtlanabilir.
    [Theory]
    [InlineData(typeof(CategoriesController), "Create", "")]
    [InlineData(typeof(CategoriesController), "Edit", "Input.")]
    [InlineData(typeof(CustomersController), "Create", "")]
    [InlineData(typeof(CustomersController), "Edit", "Input.")]
    [InlineData(typeof(SuppliersController), "Create", "")]
    [InlineData(typeof(SuppliersController), "Edit", "Input.")]
    public async Task FormSubmission_WhenServiceRejectsInput_WritesEveryErrorUnderTheFormPrefixWith400(
        Type controllerType,
        string method,
        string prefix)
    {
        ServiceError[] errors =
        [
            new(ServiceErrorCategory.Validation, "probe.name", "Ad geçersiz.", "Name"),
            new(ServiceErrorCategory.Validation, "probe.email", "E-posta geçersiz.", "Email"),
            // Alan adı taşımayan hata model düzeyinde gösterilir (NFR-ERR-07).
            new(ServiceErrorCategory.Validation, "probe.input", "Girdi geçersiz.")
        ];
        var controller = ControllerTestContext.Create(
            controllerType,
            contract => ServiceStub.Create(contract, (call, _) => FailedTask(call.ReturnType, errors)));

        var result = await ControllerTestContext.InvokeAsync(
            controller,
            ControllerAccessMatrix.Find(controllerType, method, ControllerAccessMatrix.Post));

        Assert.IsType<ViewResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, controller.Response.StatusCode);
        Assert.Equal(3, controller.ModelState.ErrorCount);
        Assert.Equal("Ad geçersiz.", Assert.Single(controller.ModelState[prefix + "Name"]!.Errors).ErrorMessage);
        Assert.Equal("E-posta geçersiz.", Assert.Single(controller.ModelState[prefix + "Email"]!.Errors).ErrorMessage);
        Assert.Equal("Girdi geçersiz.", Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage);
    }

    [Theory]
    [InlineData("Confirm", ServiceErrorCategory.Validation, OrderServiceErrorCodes.InvalidQuantity, OrderStatus.Draft, "Confirm", 400)]
    [InlineData("Confirm", ServiceErrorCategory.BusinessRule, OrderServiceErrorCodes.InsufficientStock, OrderStatus.Draft, "Confirm", 409)]
    [InlineData("Delete", ServiceErrorCategory.BusinessRule, OrderServiceErrorCodes.DraftHasStockMovements, OrderStatus.Draft, "Delete", 409)]
    [InlineData("Confirm", ServiceErrorCategory.BusinessRule, OrderServiceErrorCodes.OrderNotDraft, OrderStatus.Confirmed, "Details", 409)]
    [InlineData("Confirm", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Draft, "Confirm", 409)]
    [InlineData("Confirm", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Confirmed, "Details", 409)]
    [InlineData("Cancel", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Draft, "Cancel", 409)]
    [InlineData("Cancel", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Confirmed, "Details", 409)]
    [InlineData("Delete", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Draft, "Delete", 409)]
    [InlineData("Delete", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Cancelled, "Details", 409)]
    [InlineData("Cancel", ServiceErrorCategory.NotFound, OrderServiceErrorCodes.OrderNotFound, OrderStatus.Draft, "NotFound", 404)]
    [InlineData("Edit", ServiceErrorCategory.BusinessRule, OrderServiceErrorCodes.OrderNotDraft, OrderStatus.Confirmed, "Details", 409)]
    [InlineData("Edit", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Draft, "Edit", 409)]
    [InlineData("Edit", ServiceErrorCategory.Conflict, OrderServiceErrorCodes.ConcurrencyConflict, OrderStatus.Confirmed, "Details", 409)]
    [InlineData("Edit", ServiceErrorCategory.NotFound, OrderServiceErrorCodes.OrderNotFound, OrderStatus.Draft, "NotFound", 404)]
    [InlineData("Edit", ServiceErrorCategory.BusinessRule, OrderServiceErrorCodes.InsufficientStock, OrderStatus.Draft, "Error", 500)]
    public async Task OrderSubmission_WhenRejected_ChoosesViewFromErrorAndCurrentStatus(
        string action,
        ServiceErrorCategory category,
        string code,
        OrderStatus currentStatus,
        string expectedView,
        int expectedStatusCode)
    {
        var error = new ServiceError(category, code, Message);
        var controller = ControllerTestContext.Create<OrdersController>(
            ServiceStub.Create<IOrderQueryService>((call, _) => call.Name switch
            {
                nameof(IOrderQueryService.GetByIdAsync) =>
                    Task.FromResult(ServiceResult<OrderDetailResponse>.Success(Detail(currentStatus))),
                _ => Task.FromResult(new OrderDraftFormOptionsResponse([], [], []))
            }),
            ServiceStub.Create<IOrderService>((call, _) => FailedTask(call.ReturnType, error)));
        var input = new OrderDraftActionInputModel();

        var result = action switch
        {
            "Confirm" => await controller.ConfirmConfirmed(17, input, default),
            "Cancel" => await controller.CancelConfirmed(17, input, default),
            "Delete" => await controller.DeleteConfirmed(17, input, default),
            _ => await controller.Edit(17, null, new OrderDraftInputModel(), default)
        };

        Assert.Equal(expectedView, Assert.IsType<ViewResult>(result).ViewName);
        Assert.Equal(expectedStatusCode, controller.Response.StatusCode);
        if (expectedStatusCode is StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict)
        {
            Assert.Equal(Message, Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage);
        }
    }

    [Theory]
    [InlineData(null, true, true, OrderType.Sale)]
    [InlineData(OrderType.Purchase, true, true, OrderType.Purchase)]
    [InlineData(OrderType.Sale, false, true, OrderType.Purchase)]
    [InlineData(OrderType.Purchase, true, false, OrderType.Sale)]
    [InlineData(OrderType.Sale, false, false, OrderType.Sale)]
    [InlineData((OrderType)99, true, true, OrderType.Sale)]
    public async Task NewOrderForm_OpensRequestedTypeUnlessOnlyTheOtherHasAParty(
        OrderType? requested,
        bool hasCustomers,
        bool hasSuppliers,
        OrderType expected)
    {
        var options = new OrderDraftFormOptionsResponse(
            hasCustomers ? [new CustomerSelectionOptionResponse(7, "Test Customer")] : [],
            hasSuppliers ? [new SupplierSelectionOptionResponse(8, "Test Supplier")] : [],
            [new ProductSelectionOptionResponse(9, "Test Product", "TEST-SKU")]);
        var controller = ControllerTestContext.Create<OrdersController>(
            ServiceStub.Create<IOrderQueryService>((_, _) => Task.FromResult(options)),
            ServiceStub.Create<IOrderService>((call, _) => throw new InvalidOperationException(call.Name)));

        var result = await controller.Create(requested, default);

        var page = Assert.IsType<OrderDraftFormPageViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal(expected, page.Input.Type);
        Assert.Equal(1, Assert.Single(page.Input.Items).Quantity);
    }

    private static OrderDetailResponse Detail(OrderStatus status)
    {
        return new OrderDetailResponse(
            17,
            "SO-2026-00017",
            OrderType.Sale,
            status,
            new DateTimeOffset(2026, 9, 2, 9, 30, 0, TimeSpan.Zero),
            25m,
            7,
            "Test Customer",
            null,
            null,
            [new OrderItemResponse(4, 9, "Test Product", "TEST-SKU", 2, 12.50m, 25m)],
            "AAAAAAAAB9I=");
    }

    // Service'in dönüş tipine (Task<ServiceResult> veya Task<ServiceResult<T>>) uygun başarısız görev.
    private static object FailedTask(Type taskType, params ServiceError[] errors)
    {
        var resultType = Assert.Single(taskType.GetGenericArguments());
        var failure = resultType
            .GetMethod(nameof(ServiceResult.Failure), [typeof(IReadOnlyList<ServiceError>)])!
            .Invoke(null, [errors]);
        return typeof(Task)
            .GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(resultType)
            .Invoke(null, [failure])!;
    }
}
