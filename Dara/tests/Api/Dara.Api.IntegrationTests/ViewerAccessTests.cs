using Dara.Api.IntegrationTests.Hosting;
using Dara.Api.IntegrationTests.Routes;

namespace Dara.Api.IntegrationTests;

// somebody who sees the resource but may not do this with it is told so
public class ViewerAccessTests(World world)
{
    public static TheoryData<string> RoutesWithAViewer => ApiRoutes.Names(r => r.Viewer is not null);

    [Theory]
    [MemberData(nameof(RoutesWithAViewer))]
    public async Task ViewerWithoutTheRightIsForbidden(string name)
    {
        var route = ApiRoutes.Find(name);

        var answer = await route.SendAsync(route.Viewer!(world), world.Ids);

        answer.ShouldBe(403, "forbidden");
    }
}
