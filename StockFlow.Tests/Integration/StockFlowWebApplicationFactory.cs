using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Infrastructure.Data;

namespace StockFlow.Tests.Integration;

internal sealed class StockFlowWebApplicationFactory(string connectionString)
    : WebApplicationFactory<Program>
{
    internal const string AdminEmail = "admin.mvc@stockflow.test";
    internal const string EmployeeEmail = "employee.mvc@stockflow.test";
    internal const string ValidTestCredential = "Test-only1!Credential";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["IdentitySeed:Admin:Email"] = AdminEmail,
                ["IdentitySeed:Admin:Password"] = ValidTestCredential,
                ["IdentitySeed:Employee:Email"] = EmployeeEmail,
                ["IdentitySeed:Employee:Password"] = ValidTestCredential
            });
        });

    }
}

public abstract class MvcIntegrationTestBase : IAsyncLifetime
{
    private readonly StockFlow.Tests.Infrastructure.SqlServerTestDatabase _testDatabase =
        StockFlow.Tests.Infrastructure.SqlServerTestDatabase.Create();
    private StockFlowWebApplicationFactory? _factory;

    internal StockFlowWebApplicationFactory Factory =>
        _factory ?? throw new InvalidOperationException("MVC test hostu başlatılmadı.");

    protected HttpClient CreateClient(bool allowAutoRedirect = false)
    {
        return Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = allowAutoRedirect,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });
    }

    protected Task<HttpClient> CreateAdminClientAsync()
    {
        return CreateSignedInClientAsync(StockFlowWebApplicationFactory.AdminEmail);
    }

    protected Task<HttpClient> CreateEmployeeClientAsync()
    {
        return CreateSignedInClientAsync(StockFlowWebApplicationFactory.EmployeeEmail);
    }

    private async Task<HttpClient> CreateSignedInClientAsync(string email)
    {
        var client = CreateClient();
        using var response = await MvcTestClient.LoginAsync(client, email);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    /// <summary>Kalıcı durumu hostun yeni bir kapsamındaki bağlamla okur.</summary>
    protected async Task<T> QueryAsync<T>(Func<ApplicationDbContext, Task<T>> query)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>Domain ile kurulmuş fixture grafiğini tek <c>SaveChangesAsync</c> ile yazar.</summary>
    protected async Task SaveAsync(params object[] entities)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync();
    }

    public async Task InitializeAsync()
    {
        await _testDatabase.InitializeAsync();
        _factory = new StockFlowWebApplicationFactory(_testDatabase.ConnectionString);
    }

    public async Task DisposeAsync()
    {
        _factory?.Dispose();
        await _testDatabase.DisposeAsync();
    }
}

/// <summary>Yanıtın durum kodu, HTML'i çözülmüş gövdesi ve yönlendirme hedefi.</summary>
internal sealed record MvcResponse(HttpStatusCode Status, string Html, string? Location)
{
    public static async Task<MvcResponse> FromAsync(HttpResponseMessage response)
    {
        return new MvcResponse(
            response.StatusCode,
            WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()),
            response.Headers.Location?.OriginalString);
    }

    /// <summary>Yanıtın verilen önekteki yerel adrese yönlendirdiğini doğrular ve adresi döner.</summary>
    public string AssertRedirect(string pathPrefix)
    {
        Assert.Equal(HttpStatusCode.Redirect, Status);
        Assert.StartsWith(pathPrefix, Location, StringComparison.Ordinal);
        return Location!;
    }
}

internal static partial class MvcTestClient
{
    [GeneratedRegex(
        "<input(?=[^>]*name=\"__RequestVerificationToken\")(?=[^>]*value=\"(?<value>[^\"]+)\")[^>]*>",
        RegexOptions.IgnoreCase)]
    private static partial Regex AntiforgeryInputRegex();

    internal static async Task<string> GetAntiforgeryTokenAsync(
        HttpClient client,
        string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        return ExtractAntiforgeryToken(html);
    }

    internal static async Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        string email,
        string? returnUrl = null)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Login");
        return await client.PostAsync(
            "/Account/Login",
            CreateForm(
                ("Email", email),
                ("Password", StockFlowWebApplicationFactory.ValidTestCredential),
                ("RememberMe", "false"),
                ("ReturnUrl", returnUrl ?? string.Empty),
                ("__RequestVerificationToken", token)));
    }

    internal static FormUrlEncodedContent CreateForm(
        params (string Key, string Value)[] values)
    {
        return new FormUrlEncodedContent(values.Select(value =>
            new KeyValuePair<string, string>(value.Key, value.Value)));
    }

    internal static async Task<MvcResponse> ReadAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        return await MvcResponse.FromAsync(response);
    }

    /// <summary>
    /// Tarayıcı gibi gönderir: formu veren sayfanın antiforgery ve (varsa) satır sürümü gizli alanları verilen alanlara
    /// eklenir (DEC-019).
    /// </summary>
    internal static async Task<MvcResponse> SubmitAsync(
        HttpClient client,
        string path,
        string openedPage,
        params (string Key, string Value)[] fields)
    {
        var rowVersion = new[] { "Input.RowVersion", "RowVersion" }
            .Where(name => HasInput(openedPage, name))
            .Select(name => (name, ExtractInputValue(openedPage, name)));
        using var response = await client.PostAsync(
            path,
            CreateForm([.. fields, .. rowVersion, ("__RequestVerificationToken", ExtractAntiforgeryToken(openedPage))]));
        return await MvcResponse.FromAsync(response);
    }

    /// <summary>
    /// Hedefin kendi formu açılamayan (yok, terminal veya yetkisiz) gönderimler için antiforgery belirtecini iki rolün de
    /// görebildiği sabit formdan alır.
    /// </summary>
    internal static async Task<MvcResponse> PostWithTokenAsync(
        HttpClient client,
        string path,
        params (string Key, string Value)[] fields)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Customers/Create");
        using var response = await client.PostAsync(
            path,
            CreateForm([.. fields, ("__RequestVerificationToken", token)]));
        return await MvcResponse.FromAsync(response);
    }

    internal static string ExtractAntiforgeryToken(string html)
    {
        var match = AntiforgeryInputRegex().Match(html);
        Assert.True(match.Success, "Yanıtta antiforgery alanı bulunamadı.");
        return WebUtility.HtmlDecode(match.Groups["value"].Value);
    }

    /// <summary>Sayfayı 200 ile okur; form gönderiminden önce gizli alanları (antiforgery, satır sürümü) almak için.</summary>
    internal static async Task<string> GetPageAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>Adı verilen input'un değerini döner; satır sürümü gibi gizli alanlar tarayıcıdaki gibi geri gönderilir.</summary>
    internal static string ExtractInputValue(string html, string name)
    {
        var match = FindInput(html, name);
        Assert.True(match.Success, $"Yanıtta '{name}' alanı bulunamadı.");
        return WebUtility.HtmlDecode(match.Groups["value"].Value);
    }

    internal static bool HasInput(string html, string name)
    {
        return FindInput(html, name).Success;
    }

    private static Match FindInput(string html, string name)
    {
        return Regex.Match(
            html,
            "<input(?=[^>]*\\sname=\"" + Regex.Escape(name) + "\")(?=[^>]*\\svalue=\"(?<value>[^\"]*)\")[^>]*>",
            RegexOptions.IgnoreCase);
    }
}
