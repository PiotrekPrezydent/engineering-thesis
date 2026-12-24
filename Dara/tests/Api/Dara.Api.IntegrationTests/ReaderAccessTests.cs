using Dara.Api.IntegrationTests.Hosting;
using Dara.Api.IntegrationTests.Routes;

namespace Dara.Api.IntegrationTests;

// without these the refusals of the other tests would also pass on a host that refuses everybody
public class ReaderAccessTests(World world)
{
    public static TheoryData<string> RoutesWithAReader => ApiRoutes.Names(r => r.Reader is not null);

    [Theory]
    [MemberData(nameof(RoutesWithAReader))]
    public async Task ReaderGetsTheResource(string name)
    {
        var route = ApiRoutes.Find(name);

        var answer = await route.SendAsync(route.Reader!(world), world.Ids);

        answer.ShouldBe(200);
    }
}
