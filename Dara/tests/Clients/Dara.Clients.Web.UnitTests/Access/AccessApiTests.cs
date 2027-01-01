using System.Net;
using System.Net.Http.Json;
using Dara.Clients.Web.Api.Authorization;
using Dara.Clients.Web.UnitTests.Support;
using Dara.Contracts.Authorization.Responses;
using Dara.Contracts.Authorization.Routes;

namespace Dara.Clients.Web.UnitTests.Access;

public class AccessApiTests
{
    private static readonly string CheckPath = AuthorizationRoutes.Check("plugin", "publish_release", Guid.NewGuid()).Split('?')[0];

    // the page of a new plugin reads once what its owner may do, and the relation of the owner comes a moment later
    [Fact]
    public async Task OwnerIsAwaitedUntilItsRelationIsThere()
    {
        await using var panel = new Panel();
        var checks = 0;
        panel.Server.Answer = request => request.RequestUri!.AbsolutePath == CheckPath
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new CheckPermissionResponse(++checks == 3)) }
            : null;

        await new AccessApi(panel.Http).WaitForOwnerAsync("plugin", "publish_release", Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.Equal(3, checks);
    }

    [Fact]
    public async Task FailedCheckEndsTheWait()
    {
        await using var panel = new Panel();
        var checks = 0;
        panel.Server.Answer = request =>
        {
            if (request.RequestUri!.AbsolutePath != CheckPath)
                return null;

            checks++;
            return StubServer.Problem(HttpStatusCode.Forbidden, "forbidden");
        };

        await new AccessApi(panel.Http).WaitForOwnerAsync("plugin", "publish_release", Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.Equal(1, checks);
    }
}
