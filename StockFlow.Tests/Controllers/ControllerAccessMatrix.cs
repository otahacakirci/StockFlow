using System.Reflection;
using Microsoft.AspNetCore.Mvc.Routing;
using StockFlow.Web.Controllers;

namespace StockFlow.Tests.Controllers;

internal enum EndpointAccess
{
    Anonymous,
    SignedIn,
    Staff,
    Admin
}

/// <summary>Bir controller eylemi: metot adı, HTTP fiili, route'taki eylem adı ve etkin erişim düzeyi.</summary>
internal sealed record ControllerEndpoint(
    Type Controller,
    string Method,
    string Verb,
    string Action,
    EndpointAccess Access)
{
    public string ControllerName => Controller.Name[..^"Controller".Length];

    public MethodInfo FindMethod()
    {
        return Assert.Single(
            ControllerAccessMatrix.DeclaredActions(Controller),
            method => method.Name == Method && ControllerAccessMatrix.VerbOf(method) == Verb);
    }

    public override string ToString()
    {
        return $"{ControllerName}.{Method} {Verb} /{Action} {Access}";
    }
}

/// <summary>
/// Uygulamanın bütün uçlarının beklenen erişimi (DESIGN §4). <c>ControllerSecurityTests</c> öznitelikleri,
/// <c>Integration/MvcAuthorizationTests</c> gerçek pipeline'ı bu tek tabloya göre doğrular; yeni uç buraya eklenir.
/// </summary>
internal static class ControllerAccessMatrix
{
    public const string Get = "GET";
    public const string Post = "POST";
    public const string AnyVerb = "ANY";

    public static IReadOnlyList<ControllerEndpoint> Endpoints { get; } =
    [
        .. For<AccountController>(EndpointAccess.Anonymous, "GET Login", "POST Login", "GET AccessDenied"),
        .. For<AccountController>(EndpointAccess.SignedIn, "POST Logout"),
        .. For<HomeController>(EndpointAccess.Staff, "GET Index"),
        .. For<HomeController>(EndpointAccess.Anonymous, "ANY Error"),

        .. For<CategoriesController>(EndpointAccess.Staff, "GET Index", "GET Details"),
        .. For<CategoriesController>(
            EndpointAccess.Admin,
            "GET Create", "POST Create", "GET Edit", "POST Edit", "GET Delete", "POST DeleteConfirmed"),

        .. For<ProductsController>(EndpointAccess.Staff, "GET Index", "GET Details"),
        .. For<ProductsController>(
            EndpointAccess.Admin,
            "GET Create", "POST Create", "GET Edit", "POST Edit", "GET Delete", "POST DeleteConfirmed"),

        .. For<CustomersController>(
            EndpointAccess.Staff,
            "GET Index", "GET Details", "GET Create", "POST Create", "GET Edit", "POST Edit"),
        .. For<CustomersController>(EndpointAccess.Admin, "GET Delete", "POST DeleteConfirmed"),

        .. For<SuppliersController>(
            EndpointAccess.Admin,
            "GET Index", "GET Details", "GET Create", "POST Create", "GET Edit", "POST Edit", "GET Delete",
            "POST DeleteConfirmed"),

        .. For<OrdersController>(
            EndpointAccess.Staff,
            "GET Index", "GET Details", "GET Create", "POST Create", "GET Edit", "POST Edit"),
        .. For<OrdersController>(
            EndpointAccess.Admin,
            "GET Confirm", "POST ConfirmConfirmed", "GET Cancel", "POST CancelConfirmed", "GET Delete",
            "POST DeleteConfirmed"),

        .. For<StockMovementsController>(EndpointAccess.Staff, "GET Index", "GET Details")
    ];

    public static ControllerEndpoint Find(Type controller, string method, string verb)
    {
        return Assert.Single(
            Endpoints,
            endpoint => (endpoint.Controller, endpoint.Method, endpoint.Verb) == (controller, method, verb));
    }

    public static IEnumerable<MethodInfo> DeclaredActions(Type controller)
    {
        return controller
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName);
    }

    public static string VerbOf(MethodInfo method)
    {
        var verbs = method.GetCustomAttributes<HttpMethodAttribute>().SelectMany(attribute => attribute.HttpMethods);
        return string.Join(',', verbs) is { Length: > 0 } declared ? declared : AnyVerb;
    }

    // "<fiil> <metot>"; "...Confirmed" POST metotları onay sayfasıyla aynı route adını paylaşır.
    private static IEnumerable<ControllerEndpoint> For<TController>(EndpointAccess access, params string[] actions)
    {
        return actions.Select(entry =>
        {
            var parts = entry.Split(' ');
            return new ControllerEndpoint(
                typeof(TController),
                parts[1],
                parts[0],
                parts[1].Replace("Confirmed", string.Empty, StringComparison.Ordinal),
                access);
        });
    }
}
