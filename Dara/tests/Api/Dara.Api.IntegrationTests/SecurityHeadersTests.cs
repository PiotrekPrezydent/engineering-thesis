using Dara.Api.IntegrationTests.Hosting;

namespace Dara.Api.IntegrationTests;

// a browser reads the headers of every answer, also of a refusal
public class SecurityHeadersTests(World world)
{
    [Theory]
    [InlineData("/", 200)]
    [InlineData("/js/panel.js", 200)]
    [InlineData("/groups", 401)]
    [InlineData("/health", 200)]
    public async Task EveryAnswerTellsTheBrowserWhatItMayDo(string path, int status)
    {
        using var answer = await world.Host.Http.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(status, (int)answer.StatusCode);
        Assert.Equal("nosniff", Assert.Single(answer.Headers.GetValues("X-Content-Type-Options")));
        var policy = Assert.Single(answer.Headers.GetValues("Content-Security-Policy")).Split("; ");
        Assert.Contains("default-src 'none'", policy);
        Assert.Contains("connect-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
    }

    // the host speaks http here, the proxy in front of it https
    [Theory]
    [InlineData("https", true)]
    [InlineData("http", false)]
    public async Task BrowserComesBackOnlyOverHttps(string scheme, bool expected)
    {
        await using var host = await TestHost.StartAsync(TestContext.Current.CancellationToken,
            changes: new Dictionary<string, string> { ["ForwardedHeaders:KnownProxies:0"] = "127.0.0.1" });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Host = "dara.example";
        request.Headers.Add("X-Forwarded-For", "203.0.113.7");
        request.Headers.Add("X-Forwarded-Proto", scheme);

        using var answer = await host.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(200, (int)answer.StatusCode);
        Assert.Equal(expected, answer.Headers.Contains("Strict-Transport-Security"));
    }
}
