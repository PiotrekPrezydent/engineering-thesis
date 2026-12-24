using Dara.Api.IntegrationTests.Hosting;
using Dara.Api.IntegrationTests.Routes;

namespace Dara.Api.IntegrationTests;

// an account that has nothing to do with a resource gets the same answer as for a resource that does not exist
public class StrangerAccessTests(World world)
{
    public static TheoryData<string> RoutesWithAResource => ApiRoutes.Names(r => r.Stranger is not null);

    [Theory]
    [MemberData(nameof(RoutesWithAResource))]
    public async Task StrangerIsRefused(string name)
    {
        var route = ApiRoutes.Find(name);
        var stranger = route.Stranger!.Value;
        var nobody = route.Missing ?? stranger;

        var answers = await Task.WhenAll(route.SendAsync(world.Carol.Panel, world.Ids), route.SendAsync(world.Carol.Panel, Ids.Unknown()));

        answers[0].ShouldBe(stranger.Status, stranger.Code);
        answers[1].ShouldBe(nobody.Status, nobody.Code);
        if (route.Missing is null && !route.TextTellsForeign)
            Assert.Equal(answers[1].BodyWithoutTraceId(), answers[0].BodyWithoutTraceId());
    }
}
