using Dara.Api.IntegrationTests.Hosting;
using Dara.Api.IntegrationTests.Routes;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Api.IntegrationTests;

// a browser adds the cookie of the panel to a request of any page, so the panel's requests must say they come from it
public class PanelRequestTests(World world)
{
    // every change, and the hub with any method
    public static TheoryData<string> GuardedRoutes => ApiRoutes.Names(r => r.Changes || r.Pattern.StartsWith("/app"));

    // a page of another site, of another port or subdomain (the same site), a page without an origin, a request without any mark
    public static TheoryData<string?, string?> ForeignMarks => new()
    {
        { "cross-site", "https://evil.example" },
        { "same-site", null },
        { "none", null },
        { null, "https://evil.example" },
        { null, "null" },
        { null, "http://127.0.0.1:1" },
        { null, null },
        // the browser itself says it is another site, an equal address does not help
        { "cross-site", "(host)" }
    };

    [Theory]
    [MemberData(nameof(GuardedRoutes))]
    public async Task ChangeFromAnotherPageIsRefused(string name)
    {
        var foreignPage = world.Anna.Panel with { FetchSite = "cross-site", Origin = "https://evil.example" };

        var answer = await ApiRoutes.Find(name).SendAsync(foreignPage, world.Ids);

        answer.ShouldBe(403, "cross_site_request");
    }

    [Theory]
    [MemberData(nameof(ForeignMarks))]
    public async Task OnlyThePageOfThePanelIsTrusted(string? fetchSite, string? origin)
    {
        var caller = world.Anna.Panel with { FetchSite = fetchSite, Origin = origin == "(host)" ? HostOrigin : origin };

        var answer = await caller.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Foreign page"));

        answer.ShouldBe(403, "cross_site_request");
        Assert.DoesNotContain("Foreign page", (await world.Anna.Panel.GetAsync(GroupRoutes.Groups)).Body);
    }

    // an older browser has no Sec-Fetch-Site, then the origin is enough
    [Fact]
    public async Task OwnOriginIsTrustedWithoutTheMarkOfTheBrowser()
    {
        var caller = world.Carol.Panel with { FetchSite = null, Origin = HostOrigin };

        (await caller.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Older browser"))).ShouldBe(201);
    }

    // a device has no cookie a browser could add, so its requests are not about pages
    [Fact]
    public async Task TokenWorksFromAnyOrigin()
    {
        var caller = world.CarolsPhone.Caller with { FetchSite = "cross-site", Origin = "https://app.example" };

        (await caller.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Web app"))).ShouldBe(201);
    }

    [Fact]
    public async Task CookieNextToATokenIsStillChecked()
    {
        var caller = world.CarolsPhone.Caller with { Cookie = world.Carol.Panel.Cookie, FetchSite = "cross-site" };

        (await caller.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Both"))).ShouldBe(403, "cross_site_request");
    }

    [Theory]
    [InlineData("/plugins")]
    [InlineData("/plugins/{id}/releases")]
    public async Task FormOfThePanelNeedsItsAntiforgeryToken(string template)
    {
        var path = template.Replace("{id}", world.Ids.Plugin.ToString());

        var answer = await world.Anna.Panel.SendAsync(HttpMethod.Post, path, SamplePlugin.Form("Without a token", world.Ids.Server));

        answer.ShouldBe(400, "antiforgery_invalid");
        Assert.DoesNotContain("Without a token", (await world.Anna.Panel.GetAsync(PluginRoutes.Prefix)).Body);
    }

    private string HostOrigin => world.Host.Http.BaseAddress!.GetLeftPart(UriPartial.Authority);
}
