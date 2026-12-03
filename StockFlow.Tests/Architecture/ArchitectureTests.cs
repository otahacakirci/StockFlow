using System.Reflection;
using NetArchTest.Rules;
using StockFlow.Application.Common;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Data;
using StockFlow.Web.Controllers;
using StockFlow.Web.ModelBinding;
using StockFlow.Web.Models;
using StockFlow.Web.Services.Orders;
using StockFlow.Web.ViewModels.Orders;

namespace StockFlow.Tests.Architecture;

/// <summary>
/// Proje bağımlılık yönü (DESIGN §3.3, ARCH-04…07, AC-20; DEC-007): Web → Application + Infrastructure,
/// Infrastructure → Application + Domain, Application → Domain. Her kural, seçtiği tip kümesinin boş
/// olmadığını da doğrular; namespace taşınırsa kural sessizce geçmez.
/// </summary>
public sealed class ArchitectureTests
{
    private const string DomainNamespace = "StockFlow.Domain";
    private const string ApplicationNamespace = "StockFlow.Application";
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

    /// <summary>
    /// Web'in sunum katmanı. <c>StockFlow.Web.Services</c> bilinçli olarak dışarıdadır: Service'ler
    /// Application DTO'ları gelene kadar (#111) Web'de durur ve EF Core ile entity'leri kullanır.
    /// </summary>
    private static readonly string[] WebPresentationNamespaces =
    [
        $"{WebNamespace}.Controllers",
        $"{WebNamespace}.ViewModels",
        $"{WebNamespace}.Models",
        $"{WebNamespace}.ModelBinding",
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
            .HaveDependencyOnAny(InfrastructureNamespace, WebNamespace, AspNetCore, EntityFrameworkCore)
            .GetResult();

        AssertRule(ApplicationAssembly, result);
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
        // OrderType kullanan bir ViewModel "Order" sınıfı adıyla öneki eşleştiği için yakalanmaz.
        var entityDependents = Types.InAssembly(WebAssembly)
            .That()
            .HaveDependencyOnAny(DomainEntityClassNames())
            .GetTypes()
            .ToList();
        var orderTypeDependents = Types.InAssembly(WebAssembly)
            .That()
            .HaveDependencyOn(typeof(OrderType).FullName!)
            .GetTypes()
            .ToList();

        Assert.Contains(typeof(OrderService), entityDependents);
        Assert.Contains(typeof(OrderListItemViewModel), orderTypeDependents);
        Assert.DoesNotContain(typeof(OrderListItemViewModel), entityDependents);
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
        Assert.Contains(typeof(ErrorViewModel), selected);
        Assert.Contains(typeof(TurkishDecimalModelBinder), selected);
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
