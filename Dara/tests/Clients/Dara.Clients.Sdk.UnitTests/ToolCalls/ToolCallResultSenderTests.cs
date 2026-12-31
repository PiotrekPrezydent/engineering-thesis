using Dara.Clients.Sdk.Plugins.Execution;
using Dara.Clients.Sdk.ToolCalls;
using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Sdk.UnitTests.ToolCalls;

// the server refuses an answer over its limits for good, so the client keeps to them
public class ToolCallResultSenderTests
{
    [Fact]
    public void ResultOverTheLimitIsAFailure()
    {
        // two bytes a letter
        var letters = ToolCallResultLimits.MaxResultJsonLength / 2;
        var fits = ToolCallResultSender.Limit(new FunctionOutcome(true, new string('\u0105', letters), null));
        var tooLong = ToolCallResultSender.Limit(new FunctionOutcome(true, new string('\u0105', letters + 1), null));

        Assert.True(fits.Succeeded);
        Assert.False(tooLong.Succeeded);
        Assert.Null(tooLong.ResultJson);
        Assert.Contains("bytes of json", tooLong.Error);
    }

    [Fact]
    public void LongErrorIsCut()
    {
        var error = ToolCallResultSender.Limit(new FunctionOutcome(false, null, new string('x', ToolCallResultLimits.MaxErrorLength + 1))).Error;

        Assert.Equal(ToolCallResultLimits.MaxErrorLength, error!.Length);
    }

    [Fact]
    public void FailureWithoutATextGetsOne()
    {
        Assert.False(string.IsNullOrWhiteSpace(ToolCallResultSender.Limit(new FunctionOutcome(false, null, " ")).Error));
    }
}
