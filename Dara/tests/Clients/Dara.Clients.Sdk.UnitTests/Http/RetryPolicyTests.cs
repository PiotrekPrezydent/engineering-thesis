using System.Net;
using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Errors;

namespace Dara.Clients.Sdk.UnitTests.Http;

// which refusals the transport sends again by itself
public class RetryPolicyTests
{
    // a device that registered a moment ago, or met a parallel change
    [Theory]
    [InlineData(GroupsErrorCodes.MemberNotReady)]
    [InlineData(PluginsErrorCodes.ClientNotReady)]
    [InlineData(CommonErrorCodes.ConcurrencyConflict)]
    public void ConflictThatClearsByItselfIsTriedAFewTimes(string code)
    {
        var problem = new DaraApiException(HttpStatusCode.Conflict, code);

        Assert.InRange(RetryPolicy.NextDelay(problem, 0)!.Value, TimeSpan.FromSeconds(0.3), TimeSpan.FromSeconds(1));
        Assert.Null(RetryPolicy.NextDelay(problem, 3));
    }

    // a server that failed may have saved the change, so only the caller knows whether to repeat it
    [Theory]
    [InlineData(HttpStatusCode.Conflict, CommonErrorCodes.RuleBroken)]
    [InlineData(HttpStatusCode.Conflict, PluginsErrorCodes.ClientCannotHostPlugins)]
    [InlineData(HttpStatusCode.NotFound, CommonErrorCodes.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError, null)]
    public void OtherRefusalsGoToTheCaller(HttpStatusCode status, string? code)
    {
        Assert.Null(RetryPolicy.NextDelay(new DaraApiException(status, code), 0));
    }
}
