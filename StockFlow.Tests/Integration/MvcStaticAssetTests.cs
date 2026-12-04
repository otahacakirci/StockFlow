using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace StockFlow.Tests.Integration;

/// <summary>Ortak layout'un bağladığı statik varlıkların gerçek pipeline'da sunulduğunu doğrular.</summary>
public sealed partial class MvcStaticAssetTests : MvcIntegrationTestBase
{
    [Fact]
    public async Task LayoutStylesheets_AreAllServedToAnonymousUsers()
    {
        // Scoped CSS paketi yayında wwwroot'a kopyalanır; yayımlanmamış test hostunda static web assets
        // manifestinden okunur (framework bunu yalnız Development ortamında kendiliğinden açar).
        using var factory = Factory.WithWebHostBuilder(builder => builder.UseStaticWebAssets());
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        });

        var page = await client.GetStringAsync("/Account/Login");
        var hrefs = StylesheetLinkRegex().Matches(page)
            .Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value))
            .ToList();

        Assert.Equal(3, hrefs.Count);
        var stylesheets = new List<string>();
        foreach (var href in hrefs)
        {
            using var response = await client.GetAsync(href);

            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{href} → {(int)response.StatusCode}");
            Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
            stylesheets.Add(await response.Content.ReadAsStringAsync());
        }

        // Layout'un scoped CSS kuralları (_Layout.cshtml.css) paket üzerinden gelir.
        Assert.Contains(stylesheets, css => css.Contains(".app-brand__mark[b-", StringComparison.Ordinal));
    }

    [GeneratedRegex("<link rel=\"stylesheet\" href=\"(?<href>[^\"]+)\"")]
    private static partial Regex StylesheetLinkRegex();
}
