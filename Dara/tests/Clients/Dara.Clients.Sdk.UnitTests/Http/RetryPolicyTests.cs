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

    // a server that is busy says for how long; a caller would not wait minutes in silence
    [Fact]
    public void PauseTheServerAsksForIsKeptUnlessItIsLong()
    {
        var allowed = new DaraApiException(HttpStatusCode.TooManyRequests) { RetryAfter = TimeSpan.FromSeconds(10) };
        var tooLong = new DaraApiException(HttpStatusCode.TooManyRequests) { RetryAfter = TimeSpan.FromSeconds(11) };

        Assert.InRange(RetryPolicy.NextDelay(allowed, 0)!.Value, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(11));
        Assert.Null(RetryPolicy.NextDelay(tooLong, 0));
    }

    // these the answer to a tool call and a refresh of the session send again until they get through
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, null, true)]
    [InlineData(HttpStatusCode.RequestTimeout, null, true)]
    [InlineData(HttpStatusCode.TooManyRequests, null, true)]
    [InlineData(HttpStatusCode.Conflict, CommonErrorCodes.ConcurrencyConflict, true)]
    [InlineData(HttpStatusCode.Conflict, GroupsErrorCodes.ToolCallNotAwaiting, false)]
    [InlineData(HttpStatusCode.Unauthorized, IdentityErrorCodes.RefreshRevoked, false)]
    [InlineData(HttpStatusCode.NotFound, null, false)]
    public void RefusalIsEitherForNowOrFinal(HttpStatusCode status, string? code, bool isTransient)
    {
        Assert.Equal(isTransient, RetryPolicy.IsTransient(new DaraApiException(status, code)));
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
