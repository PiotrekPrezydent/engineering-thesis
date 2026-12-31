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

    private static string Print(string status, Guid? reader)
    {
        var written = new StringWriter();
        var run = new AgentRunResponse(Guid.NewGuid(), Guid.NewGuid(), Author, Guid.NewGuid(), "switch the lamp on", status, null, Guid.NewGuid(),
            "Gemini", "model", DateTime.UtcNow, null, [], [], [], 10, 5);
        new AgentRunPrinter(new ConsoleOutput(written, written)).PrintRun(run, reader);
        return written.ToString();
    }
}
