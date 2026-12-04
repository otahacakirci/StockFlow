using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace StockFlow.Tests.Controllers;

/// <summary>Application Service sözleşmelerinin tek genel stub'ı: her çağrıyı verilen yanıtlayıcıya iletir.</summary>
public class ServiceStub : DispatchProxy
{
    private Func<MethodInfo, object?[], object?> respond = (method, _) =>
        throw new InvalidOperationException($"Beklenmeyen Service çağrısı: {method.Name}.");

    public static object Create(Type contract, Func<MethodInfo, object?[], object?> respond)
    {
        var proxy = DispatchProxy.Create(contract, typeof(ServiceStub));
        ((ServiceStub)proxy).respond = respond;
        return proxy;
    }

    public static T Create<T>(Func<MethodInfo, object?[], object?> respond)
        where T : class
    {
        return (T)Create(typeof(T), respond);
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        return respond(targetMethod!, args ?? []);
    }
}

/// <summary>DB'siz controller testlerinin kurulumu: bağımlılıklar, istek bağlamı ve eylem çağrısı.</summary>
internal static class ControllerTestContext
{
    public static TController Create<TController>(params object[] services)
        where TController : Controller
    {
        return (TController)Create(
            typeof(TController),
            contract => Assert.Single(services, contract.IsInstanceOfType));
    }

    public static Controller Create(Type controllerType, Func<Type, object> resolve)
    {
        var constructor = Assert.Single(controllerType.GetConstructors());
        var arguments = constructor.GetParameters()
            .Select(parameter => parameter.ParameterType)
            .Select(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ILogger<>)
                ? Activator.CreateInstance(typeof(NullLogger<>).MakeGenericType(type.GetGenericArguments()))!
                : resolve(type))
            .ToArray();
        var controller = (Controller)constructor.Invoke(arguments);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, "test-user")],
                    authenticationType: "Test"))
            }
        };
        controller.Url = new TestUrlHelper("/" + controllerType.Name);
        return controller;
    }

    /// <summary>Eylemi boş girdi modelleri, örnek kimlik ve verilen iptal belirteciyle çağırır.</summary>
    public static async Task<IActionResult> InvokeAsync(
        Controller controller,
        ControllerEndpoint endpoint,
        CancellationToken cancellationToken = default)
    {
        var method = endpoint.FindMethod();
        var arguments = method.GetParameters()
            .Select(parameter => Argument(parameter.ParameterType, cancellationToken))
            .ToArray();

        return await (Task<IActionResult>)method.Invoke(controller, arguments)!;
    }

    private static object? Argument(Type type, CancellationToken cancellationToken)
    {
        if (type == typeof(CancellationToken))
        {
            return cancellationToken;
        }

        if (type == typeof(int))
        {
            return 7;
        }

        return type == typeof(string) || Nullable.GetUnderlyingType(type) is not null
            ? null
            : Activator.CreateInstance(type);
    }
}
