using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Razor.Hosting;
using NetArchTest.Rules;
using StockFlow.Application.Common;
using StockFlow.Application.Orders;
using StockFlow.Application.Ports;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Web.Controllers;
using StockFlow.Web.Mapping;
using StockFlow.Web.ModelBinding;
using StockFlow.Web.Models;
using StockFlow.Web.TagHelpers;
using StockFlow.Web.ViewComponents;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Tests.Architecture;

/// <summary>
/// Proje bağımlılık yönü (DESIGN §3.3, ARCH-04…09, AC-20, AC-21; DEC-007): Web → Application + Infrastructure,
/// Infrastructure → Application + Domain, Application → Domain. Her kural, seçtiği tip kümesinin boş
/// olmadığını da doğrular; namespace taşınırsa kural sessizce geçmez.
/// </summary>
public sealed class ArchitectureTests
{
    private const string DomainNamespace = "StockFlow.Domain";
    private const string ApplicationNamespace = "StockFlow.Application";
    private const string ApplicationPortsNamespace = "StockFlow.Application.Ports";
    private const string SqlClient = "Microsoft.Data.SqlClient";
    private const string InfrastructureNamespace = "StockFlow.Infrastructure";
    private const string InfrastructureDataNamespace = "StockFlow.Infrastructure.Data";
    private const string WebNamespace = "StockFlow.Web";
    private const string AspNetCore = "Microsoft.AspNetCore";
    private const string AspNetCoreMvc = "Microsoft.AspNetCore.Mvc";
    private const string AspNetCoreHttp = "Microsoft.AspNetCore.Http";
    private const string EntityFrameworkCore = "Microsoft.EntityFrameworkCore";
    private const string MicrosoftExtensions = "Microsoft.Extensions";
    private const string DataAnnotations = "System.ComponentModel.DataAnnotations";

    /// <summary>Derlenmiş Razor görünümlerinin namespace'i.</summary>
    private const string CompiledViewsNamespace = "AspNetCoreGeneratedDocument";

    private static readonly Assembly DomainAssembly = typeof(Order).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(ServiceResult).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(ApplicationDbContext).Assembly;
    private static readonly Assembly WebAssembly = typeof(OrdersController).Assembly;

    /// <summary>Web'in sunum katmanı; composition root (<c>Program</c>) dışındaki bütün Web kodu.</summary>
    private static readonly string[] WebPresentationNamespaces =
    [
        $"{WebNamespace}.Controllers",
        $"{WebNamespace}.ViewModels",
        $"{WebNamespace}.Mapping",
        $"{WebNamespace}.Models",
        $"{WebNamespace}.ModelBinding",
        $"{WebNamespace}.TagHelpers",
        $"{WebNamespace}.ViewComponents",
        CompiledViewsNamespace,
    ];

    [Fact]
    public void Domain_DoesNotDependOnOtherProjectsOrFrameworks()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                ApplicationNamespace,
                InfrastructureNamespace,
                WebNamespace,
                AspNetCore,
                EntityFrameworkCore,
                MicrosoftExtensions,
                DataAnnotations)
            .GetResult();

        AssertRule(DomainAssembly, result);
    }

    [Fact]
    public void DomainEntities_ExposeNoPublicSettersOrParameterlessConstructors()
    {
        // ARCH-04, AC-22: entity durumu yalnız factory ve davranış metotlarıyla değişir; EF Core private kurucu ve
        // private setter'ları kullanır. init erişimcisi de dışarıdan yazım sayılır.
        var entityTypes = DomainAssembly.GetExportedTypes()
            .Where(type => type.Namespace == typeof(Order).Namespace)
            .Where(type => type.IsClass && !(type.IsAbstract && type.IsSealed))
            .ToList();
        Assert.Contains(typeof(Order), entityTypes);
        Assert.Contains(typeof(Product), entityTypes);
        Assert.Contains(typeof(StockMovement), entityTypes);

        var violations = entityTypes
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.SetMethod is { IsPublic: true } or { IsFamilyOrAssembly: true })
                .Select(property => $"{type.Name}.{property.Name} setter"))
            .Concat(entityTypes
                .Where(type => type.GetConstructor(Type.EmptyTypes) is { IsPublic: true })
                .Select(type => $"{type.Name} public parameterless constructor"))
            .ToList();

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void Domain_ReferencesOnlyBaseClassLibraryAssemblies()
    {
        var nonFrameworkReferences = DomainAssembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name != "netstandard" && !name.StartsWith("System", StringComparison.Ordinal))
            .ToList();

        Assert.Empty(nonFrameworkReferences);
    }

    [Fact]
    public void Application_DoesNotDependOnInfrastructureWebMvcOrEntityFrameworkCore()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNamespace, WebNamespace, AspNetCore, EntityFrameworkCore, SqlClient)
            .GetResult();

        AssertRule(ApplicationAssembly, result);

        // Kural boş bir projede de geçerdi; Service'lerin ve DTO'ların gerçekten burada olduğu doğrulanır.
        var types = Types.InAssembly(ApplicationAssembly).GetTypes().ToList();
        Assert.Contains(typeof(OrderService), types);
        Assert.Contains(typeof(OrderDraftRequest), types);
        Assert.Contains(typeof(OrderDetailResponse), types);
    }

    [Fact]
    public void Application_ReferencesNoWebOrPersistenceAssemblies()
    {
        var references = ApplicationAssembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .ToList();

        Assert.Contains(DomainNamespace, references);
        Assert.DoesNotContain(
            references,
            name => name == WebNamespace
                || name == InfrastructureNamespace
                || name.StartsWith(AspNetCore, StringComparison.Ordinal)
                || name.StartsWith(EntityFrameworkCore, StringComparison.Ordinal)
                || name.StartsWith(SqlClient, StringComparison.Ordinal));
    }

    [Fact]
    public void ApplicationContracts_CarryNoDataAnnotationsOrMvcTypes()
    {
        var contracts = Types.InAssembly(ApplicationAssembly)
            .That()
            .HaveNameEndingWith("Request")
            .Or()
            .HaveNameEndingWith("Response");
        var selected = contracts.GetTypes().ToList();
        Assert.Contains(typeof(OrderDraftRequest), selected);
        Assert.Contains(typeof(OrderDetailResponse), selected);

        var result = contracts
            .ShouldNot()
            .HaveDependencyOnAny(DataAnnotations, AspNetCore)
            .GetResult();

        AssertSuccessful(result);
    }

    [Theory]
    [InlineData(typeof(ServiceResult))]
    [InlineData(typeof(ApplicationDbContext))]
    public void InnerLayers_DoNotExposeInternalsToOuterLayers(Type markerType)
    {
        var friends = markerType.Assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
            .Select(attribute => attribute.AssemblyName)
            .ToList();

        Assert.Equal(["StockFlow.Tests"], friends);
    }

    [Fact]
    public void Web_HasNoServiceLayerOfItsOwn()
    {
        var types = Types.InAssembly(WebAssembly).GetTypes().ToList();

        Assert.Contains(typeof(OrdersController), types);
        Assert.DoesNotContain(
            types,
            type => type.Namespace?.StartsWith($"{WebNamespace}.Services", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void RecordControllers_ShareHelpersAndResultMappingThroughTheBaseController()
    {
        // NFR-ERR-07: ortak 404/500/dönüş URL yardımcıları ve sonuç eşlemesi yalnız tabanda tanımlanır. Home yalnız
        // dashboard ve hata sayfası, Account ise Identity akışıdır; kayıt controller'ı değildirler.
        var controllers = WebAssembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type))
            .ToList();
        var recordControllers = controllers
            .Except([typeof(HomeController), typeof(AccountController)])
            .ToList();
        Assert.Contains(typeof(OrdersController), recordControllers);
        Assert.Contains(typeof(CustomersController), recordControllers);

        Assert.All(recordControllers, controller => Assert.True(
            controller.IsSubclassOf(typeof(AppControllerBase)),
            controller.Name));

        string[] sharedHelpers =
        [
            "NotFoundView",
            "UnexpectedFailure",
            "CreateErrorViewModel",
            "GetLocalReturnUrl",
            "MapResult",
            "MapFailure",
            "AddFieldErrors"
        ];
        const BindingFlags declared = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.Public | BindingFlags.NonPublic;
        var copies = recordControllers.Append(typeof(HomeController))
            .SelectMany(controller => controller.GetMethods(declared)
                .Where(method => sharedHelpers.Contains(method.Name))
                .Select(method => $"{controller.Name}.{method.Name}"))
            .ToList();

        Assert.Empty(copies);
    }

    [Fact]
    public void Web_HasASingleSharedNotFoundView()
    {
        // FR-UX-06: klasöre özel bir NotFound görünümü ortak görünümü sessizce gölgeler.
        var notFoundViews = new RazorCompiledItemLoader().LoadItems(WebAssembly)
            .Select(item => item.Identifier)
            .Where(identifier => identifier.EndsWith("/NotFound.cshtml", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(["/Views/Shared/NotFound.cshtml"], notFoundViews);
    }

    [Fact]
    public void WebPresentation_DoesNotDependOnApplicationPorts()
    {
        // Controller → Service sınırı: port'lar yalnız Application Service'leri ve Infrastructure içindir.
        Assert.NotEmpty(Types.InAssembly(ApplicationAssembly)
            .That()
            .ResideInNamespace(ApplicationPortsNamespace)
            .GetTypes());
        Assert.Equal(ApplicationPortsNamespace, typeof(IOrderRepository).Namespace);

        var result = WebPresentationTypes()
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationPortsNamespace)
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnWebOrMvc()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(WebNamespace, AspNetCoreMvc, AspNetCoreHttp)
            .GetResult();

        AssertRule(InfrastructureAssembly, result);
    }

    [Fact]
    public void ProjectReferences_FollowAllowedDirection()
    {
        var allowed = new Dictionary<Assembly, string[]>
        {
            [DomainAssembly] = [],
            [ApplicationAssembly] = [DomainNamespace],
            [InfrastructureAssembly] = [ApplicationNamespace, DomainNamespace],
            [WebAssembly] = [ApplicationNamespace, InfrastructureNamespace, DomainNamespace],
        };

        foreach (var (assembly, allowedReferences) in allowed)
        {
            var forbidden = assembly.GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(name => name.StartsWith("StockFlow", StringComparison.Ordinal))
                .Except(allowedReferences)
                .ToList();

            Assert.True(
                forbidden.Count == 0,
                $"{assembly.GetName().Name} izin verilmeyen projelere bağlı: {string.Join(", ", forbidden)}");
        }
    }

    [Fact]
    public void WebPresentation_DoesNotDependOnPersistence()
    {
        var result = WebPresentationTypes()
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureDataNamespace, EntityFrameworkCore)
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void WebPresentation_DoesNotDependOnDomainEntityClasses()
    {
        // "Web Domain'e doğrudan yazmaz": sunum katmanı entity enum'larını gösterebilir, ama entity
        // sınıflarını oluşturamaz veya değiştiremez; Domain'e yazım yalnız Service'ler üzerinden olur.
        var result = WebPresentationTypes()
            .ShouldNot()
            .HaveDependencyOnAny(DomainEntityClassNames())
            .GetResult();

        AssertSuccessful(result);
    }

    [Fact]
    public void EntityClassDependencyRule_MatchesWholeTypeNamesOnly()
    {
        // Pozitif kontrol: kural gerçek entity bağımlılığını yakalar; negatif kontrol: yalnız
        // OrderType kullanan bir çıktı modeli "Order" sınıfı adıyla öneki eşleştiği için yakalanmaz.
        var entityDependents = Types.InAssembly(ApplicationAssembly)
            .That()
            .HaveDependencyOnAny(DomainEntityClassNames())
            .GetTypes()
            .ToList();
        var orderTypeDependents = Types.InAssembly(ApplicationAssembly)
            .That()
            .HaveDependencyOn(typeof(OrderType).FullName!)
            .GetTypes()
            .ToList();

        Assert.Contains(typeof(OrderService), entityDependents);
        Assert.Contains(typeof(OrderListItemResponse), orderTypeDependents);
        Assert.DoesNotContain(typeof(OrderListItemResponse), entityDependents);
    }

    private static string[] DomainEntityClassNames()
    {
        var names = DomainAssembly.GetExportedTypes()
            .Where(type => type.Namespace == typeof(Order).Namespace)
            .Where(type => type.IsClass && !(type.IsAbstract && type.IsSealed))
            .Select(type => type.FullName!)
            .ToArray();

        Assert.Contains(typeof(Order).FullName!, names);
        Assert.DoesNotContain(typeof(OrderType).FullName!, names);
        return names;
    }

    private static PredicateList WebPresentationTypes()
    {
        var predicates = Types.InAssembly(WebAssembly).That().ResideInNamespaceStartingWith(WebPresentationNamespaces[0]);
        foreach (var name in WebPresentationNamespaces.Skip(1))
        {
            predicates = predicates.Or().ResideInNamespaceStartingWith(name);
        }

        var selected = predicates.GetTypes().ToList();
        Assert.Contains(typeof(OrdersController), selected);
        Assert.Contains(typeof(OrderListItemViewModel), selected);
        Assert.Contains(typeof(OrderMappings), selected);
        Assert.Contains(typeof(ErrorViewModel), selected);
        Assert.Contains(typeof(TurkishDecimalModelBinder), selected);
        Assert.Contains(typeof(ActiveNavTagHelper), selected);
        Assert.Contains(typeof(PaginationViewComponent), selected);
        Assert.Contains(selected, type => type.Namespace == CompiledViewsNamespace);
        return predicates;
    }

    private static void AssertRule(Assembly assembly, TestResult result)
    {
        Assert.NotEmpty(Types.InAssembly(assembly).GetTypes());
        AssertSuccessful(result);
    }

    private static void AssertSuccessful(TestResult result) =>
        Assert.True(
            result.IsSuccessful,
            $"Kuralı ihlal eden tipler: {string.Join(", ", result.FailingTypeNames ?? [])}");
}
