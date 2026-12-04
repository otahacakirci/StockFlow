using StockFlow.Web.Controllers;

namespace StockFlow.Tests.Controllers;

/// <summary>
/// Service çağıran bütün eylemler için ortak sözleşme (DB'siz): istek iptal belirteci Service'e iletilir ve Service
/// exception'ı controller'da yutulmaz; merkezi middleware'e yayılır (NFR-ERR-03).
/// </summary>
public sealed class ControllerServiceCallTests
{
    public static TheoryData<Type, string, string> ServiceActions()
    {
        var data = new TheoryData<Type, string, string>();
        foreach (var endpoint in ControllerAccessMatrix.Endpoints.Where(endpoint => endpoint.FindMethod()
                     .GetParameters()
                     .Any(parameter => parameter.ParameterType == typeof(CancellationToken))))
        {
            data.Add(endpoint.Controller, endpoint.Method, endpoint.Verb);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ServiceActions))]
    public async Task Action_ForwardsCancellationTokenAndDoesNotSwallowServiceException(
        Type controllerType,
        string method,
        string verb)
    {
        var received = new List<CancellationToken>();
        var controller = ControllerTestContext.Create(
            controllerType,
            contract => ServiceStub.Create(contract, (_, arguments) =>
            {
                received.Add(arguments.OfType<CancellationToken>().Single());
                throw new TestUnexpectedException();
            }));
        var endpoint = ControllerAccessMatrix.Find(controllerType, method, verb);
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAsync<TestUnexpectedException>(
            () => ControllerTestContext.InvokeAsync(controller, endpoint, cancellation.Token));

        Assert.Equal([cancellation.Token], received);
    }

    [Fact]
    public void ServiceActions_CoverEveryRecordControllerAndDashboard()
    {
        var covered = ServiceActions().Select(row => (Type)row[0]).Distinct().ToList();

        Assert.Equal(7, covered.Count);
        Assert.Contains(typeof(HomeController), covered);
        Assert.Contains(typeof(OrdersController), covered);
    }

    private sealed class TestUnexpectedException : Exception;
}
