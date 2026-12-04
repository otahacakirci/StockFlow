using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Security;
using StockFlow.Web.Controllers;

namespace StockFlow.Tests.Controllers;

/// <summary>Yetki ve antiforgery özniteliklerinin erişim matrisine uyduğunu doğrular (DESIGN §4, SEC-*; DB'siz).</summary>
public sealed class ControllerSecurityTests
{
    [Fact]
    public void EveryControllerAction_MatchesTheAccessMatrix()
    {
        var declared = typeof(OrdersController).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type))
            .SelectMany(controller => ControllerAccessMatrix
                .DeclaredActions(controller)
                .Select(method => Describe(controller, method)));

        Assert.Equal(Sorted(ControllerAccessMatrix.Endpoints), Sorted(declared));
    }

    [Fact]
    public void EveryPostAction_ValidatesAntiforgeryToken()
    {
        var posts = ControllerAccessMatrix.Endpoints
            .Where(endpoint => endpoint.Verb == ControllerAccessMatrix.Post)
            .ToList();

        Assert.NotEmpty(posts);
        Assert.All(posts, endpoint => Assert.NotNull(
            endpoint.FindMethod().GetCustomAttribute<ValidateAntiForgeryTokenAttribute>()));
    }

    private static IEnumerable<string> Sorted(IEnumerable<ControllerEndpoint> endpoints)
    {
        return endpoints.Select(endpoint => endpoint.ToString()).Order(StringComparer.Ordinal).ToList();
    }

    private static ControllerEndpoint Describe(Type controller, MethodInfo method)
    {
        return new ControllerEndpoint(
            controller,
            method.Name,
            ControllerAccessMatrix.VerbOf(method),
            method.GetCustomAttribute<ActionNameAttribute>()?.Name ?? method.Name,
            Access(controller, method));
    }

    // Sınıf ve eylem öznitelikleri birlikte uygulanır: rol kümeleri kesişir, öznitelik yoksa fallback policy kimlik ister.
    private static EndpointAccess Access(Type controller, MethodInfo method)
    {
        if (controller.IsDefined(typeof(AllowAnonymousAttribute)) || method.IsDefined(typeof(AllowAnonymousAttribute)))
        {
            return EndpointAccess.Anonymous;
        }

        var roleSets = controller.GetCustomAttributes<AuthorizeAttribute>()
            .Concat(method.GetCustomAttributes<AuthorizeAttribute>())
            .Where(attribute => attribute.Roles is not null)
            .Select(attribute => attribute.Roles!.Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToList();
        if (roleSets.Count == 0)
        {
            return EndpointAccess.SignedIn;
        }

        var roles = roleSets.Aggregate((allowed, next) => allowed.Intersect(next).ToArray()).Order().ToList();
        if (roles.SequenceEqual([AppRoles.Admin]))
        {
            return EndpointAccess.Admin;
        }

        Assert.Equal([AppRoles.Admin, AppRoles.Employee], roles);
        return EndpointAccess.Staff;
    }
}
