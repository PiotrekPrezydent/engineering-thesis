using Dara.Api.IntegrationTests.Hosting;
using Dara.Api.IntegrationTests.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Api.IntegrationTests;

// which routes there are and who gets in at all
public class RouteTableTests(World world)
{
    public static TheoryData<string> EveryRoute => ApiRoutes.Names(_ => true);
    public static TheoryData<string> PanelRoutes => ApiRoutes.Names(r => r.Access == Access.Panel);

    [Fact]
    public void EveryRouteOfTheHostHasARow()
    {
        var host = world.Host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            // the files of the panel, a script or a picture each
            .Where(e => e.Metadata.GetMetadata<StaticAssetDescriptor>() is null)
            .SelectMany(e => MethodsOf(e).Select(m => $"{m} /{e.RoutePattern.RawText!.Trim('/')}"))
            .Order(StringComparer.Ordinal);

        Assert.Equal(ApiRoutes.All.Select(r => r.ToString()).Order(StringComparer.Ordinal), host);
    }

    [Fact]
    public void EveryRouteWithAnIdSaysWhatAStrangerGets()
    {
        // the pages of the panel take any path
        Assert.DoesNotContain(ApiRoutes.All, r => r.Pattern.Contains('{') && !r.Pattern.Contains("{*") && r.Stranger is null);
    }

    [Theory]
    [MemberData(nameof(EveryRoute))]
    public async Task OnlyPublicRoutesWorkWithoutSigningIn(string name)
    {
        var route = ApiRoutes.Find(name);

        var answer = await route.SendAsync(world.Host.Anonymous, world.Ids);

        // a public route may refuse a wrong password or code with 401 too, but then it says so with its code
        var turnedAway = answer.Status == 401 && answer.Code is null;
        Assert.True(turnedAway == (route.Access != Access.Public), answer.ToString());
    }

    [Theory]
    [MemberData(nameof(PanelRoutes))]
    public async Task RouteOfThePanelRefusesATokenOfADevice(string name)
    {
        var answer = await ApiRoutes.Find(name).SendAsync(world.AnnasPhone.Caller, world.Ids);

        answer.ShouldBe(401);
    }

    // HEAD comes with every GET of a page
    private static IEnumerable<string> MethodsOf(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];
        return methods.Count == 0 ? ["*"] : methods.Where(m => m != HttpMethods.Head);
    }
}
