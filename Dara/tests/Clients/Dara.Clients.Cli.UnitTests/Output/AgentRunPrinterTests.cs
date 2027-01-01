using Dara.Clients.Cli.Output;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Values;

namespace Dara.Clients.Cli.UnitTests.Output;

public class AgentRunPrinterTests
{
    private static readonly Guid Author = Guid.NewGuid();

    // the plan reaches every member that takes part, the server takes the decision only from the author
    [Theory]
    [InlineData(AgentRunStatuses.AwaitingApproval, "approve: ap ")]
    [InlineData(AgentRunStatuses.Executing, "cancel: cr ")]
    public void OnlyTheAuthorGetsTheCommandsThatDecideAboutTheRun(string status, string command)
    {
        Assert.Contains(command, Print(status, Author));
        Assert.DoesNotContain(command, Print(status, Guid.NewGuid()));
        Assert.DoesNotContain(command, Print(status, null));
    }

    // the author has to see which steps run on its own devices before it approves
    [Fact]
    public void StepsOnDevicesOfTheReaderAreMarked()
    {
        var text = Print(AgentRunStatuses.AwaitingApproval, Author, Step(1, "Phone 1 #3f2a91c4", mine: true), Step(2, "Phone 1 #77b0e215", mine: false));

        Assert.Contains("1. Phone 1 #3f2a91c4 (yours) Lamp.TurnOn", text);
        Assert.Contains("2. Phone 1 #77b0e215 Lamp.TurnOn", text);
    }

    private static PlanStepResponse Step(int number, string executor, bool mine) => new(Guid.NewGuid(), number, Guid.NewGuid(), executor, mine,
        Guid.NewGuid(), "Lamp.TurnOn", "{}", PlanStepStatuses.Pending, null, null, null);

    private static string Print(string status, Guid? reader, params PlanStepResponse[] steps)
    {
        var written = new StringWriter();
        var run = new AgentRunResponse(Guid.NewGuid(), Guid.NewGuid(), Author, Guid.NewGuid(), "switch the lamp on", status, null, Guid.NewGuid(),
            "Gemini", "model", DateTime.UtcNow, null, [], [], steps, 10, 5);
        new AgentRunPrinter(new ConsoleOutput(written, written)).PrintRun(run, reader);
        return written.ToString();
    }
}
