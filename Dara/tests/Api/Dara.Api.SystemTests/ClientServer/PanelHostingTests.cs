using System.Net;
using System.Text.RegularExpressions;
using Dara.Contracts.Clients;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Api.SystemTests.ClientServer;

// the api host serves the panel (Blazor WebAssembly) at its root without a session: pages are /, /login and /my/...,
// every other path stays the api; the test host is not Development, so it also covers the static web assets of the
// build output (UseStaticWebAssets)
public class PanelHostingTests
{
    private const string PanelBase = "<base href=\"/\"";

    private static HttpClient NewClient(AppHubTestHost host) =>
        new(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = host.Http.BaseAddress };

    [Fact]
    public async Task RootGivesThePanelWithoutASession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        var response = await http.GetAsync("/", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(PanelBase, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    [Theory]
    [InlineData("/login")]
    [InlineData("/my/account")]
    [InlineData("/my/clients/7d1f3a52-4c1e-4f7a-9a51-2f0c3b8e6d10")]
    [InlineData("/my/plugins/abc")]
    public async Task PagesOfThePanelGiveTheIndex(string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        var response = await http.GetAsync(path, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(PanelBase, await response.Content.ReadAsStringAsync(cancellationToken));
    }

    [Theory]
    [InlineData("/panel")]
    [InlineData("/panel/")]
    [InlineData("/panel/plugins/abc")]
    public async Task OldPanelAddressesRedirectToTheRoot(string path)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        var response = await http.GetAsync(path, cancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task BlazorBootScriptIsServedWithItsContent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        // the script tag of index.html names the script; an empty body with status 200 means missing static web assets
        var index = await http.GetStringAsync("/", cancellationToken);
        var source = Regex.Match(index, @"<script src=""(_framework/blazor\.webassembly[^""]*\.js)""").Groups[1].Value;
        Assert.NotEmpty(source);

        var response = await http.GetAsync("/" + source, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(body.Length > 10_000, $"the script has {body.Length} characters");
    }

    [Fact]
    public async Task EveryGetRouteOfTheApiStaysTheApi()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        WebApplication? app = null;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken, mapExtra: built => app = built);
        using var http = NewClient(host);

        var routes = app!.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Order != int.MaxValue && e.Metadata.GetMetadata<StaticAssetDescriptor>() is null)
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains(HttpMethods.Get) ?? true)
            .Select(e => SamplePath(e.RoutePattern.RawText ?? ""))
            .Distinct()
            .ToList();
        Assert.Contains(ClientRoutes.AccountClients, routes);
        Assert.True(routes.Count > 20, $"only {routes.Count} get routes found");

        foreach (var path in routes)
        {
            var response = await http.GetAsync(path, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            Assert.False(body.Contains(PanelBase), $"GET {path} gives the panel ({(int)response.StatusCode})");
        }
    }

    [Fact]
    public async Task UnknownPathsAreNotThePanelAndMissingFilesAreNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(ClientRoutes.AccountClients, cancellationToken)).StatusCode);
        foreach (var path in new[] { "/missing", "/account/missing", "/clients/missing/x" })
        {
            var response = await http.GetAsync(path, cancellationToken);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain(PanelBase, await response.Content.ReadAsStringAsync(cancellationToken));
        }

        // a path with a dot in the last segment is a file: not the index, no session needed to learn it is missing
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/my/missing.js", cancellationToken)).StatusCode);
    }

    // a path of a route pattern with a sample value for every parameter (a guid fits ids, text fits the rest)
    private static string SamplePath(string pattern)
    {
        var path = Regex.Replace(pattern, @"\{\*{0,2}([^}:=?]+)[^}]*\}", match =>
            match.Groups[1].Value.EndsWith("id", StringComparison.OrdinalIgnoreCase) || match.Value.Contains(":guid")
                ? Guid.NewGuid().ToString()
                : match.Value.Contains(":int") || match.Value.Contains(":long") ? "1" : "x");
        // a group with MapGet("/") gives a trailing slash
        return "/" + path.Trim('/');
    }
}
