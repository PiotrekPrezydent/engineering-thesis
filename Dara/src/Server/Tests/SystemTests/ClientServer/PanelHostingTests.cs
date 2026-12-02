using System.Net;
using System.Text.RegularExpressions;
using Dara.Shared.Contracts.Clients;

namespace Dara.Server.SystemTests.ClientServer;

// the api host serves the panel (Blazor WebAssembly) under /panel/ without a session; the test host is not Development,
// so it also covers the static web assets of the build output (UseStaticWebAssets)
public class PanelHostingTests
{
    private static HttpClient NewClient(AppHubTestHost host) =>
        new(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = host.Http.BaseAddress };

    [Fact]
    public async Task PanelIndexIsServedWithoutASession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        var response = await http.GetAsync("/panel/", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<base href=\"/panel/\"", await response.Content.ReadAsStringAsync(cancellationToken));
    }

    [Fact]
    public async Task DeepLinkGivesTheIndex()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        var response = await http.GetAsync("/panel/plugins/abc", cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<base href=\"/panel/\"", await response.Content.ReadAsStringAsync(cancellationToken));
    }

    [Fact]
    public async Task PanelWithoutTheSlashRedirects()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        var response = await http.GetAsync("/panel", cancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/panel/", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task BlazorBootScriptIsServedWithItsContent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        // the script tag of index.html names the script; an empty body with status 200 means missing static web assets
        var index = await http.GetStringAsync("/panel/", cancellationToken);
        var source = Regex.Match(index, @"<script src=""(_framework/blazor\.webassembly[^""]*\.js)""").Groups[1].Value;
        Assert.NotEmpty(source);

        var response = await http.GetAsync("/panel/" + source, cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        Assert.True(body.Length > 10_000, $"the script has {body.Length} characters");
    }

    [Fact]
    public async Task AccountRoutesStayUnauthorizedAndMissingFilesAreNotFound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        using var http = NewClient(host);

        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(ClientRoutes.AccountClients, cancellationToken)).StatusCode);

        // a path with a dot in the last segment is a file: not the index, no session needed to learn it is missing
        var missing = await http.GetAsync("/panel/missing.js", cancellationToken);
        Assert.NotEqual(HttpStatusCode.OK, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
