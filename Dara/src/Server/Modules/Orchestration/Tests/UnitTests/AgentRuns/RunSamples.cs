using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ExecutionPlans;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns.ToolCalls;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using static Dara.Server.Modules.Orchestration.UnitTests.OrchestrationSamples;

namespace Dara.Server.Modules.Orchestration.UnitTests.AgentRuns;

// a run of the phone owner in a group with the laptop, started with the tools of both
internal sealed class RunSamples
{
    public SampleClient PhoneClient { get; } = Phone;
    public SampleClient LaptopClient { get; } = Laptop;
    public Group Group { get; }

    public RunSamples()
    {
        Group = GroupOf(PhoneClient, LaptopClient);
    }

    public AgentRun Start(string prompt = "tell me the battery level")
    {
        return AgentRun.Start(Group.ToSnapshot(), [PhoneClient.Participant, LaptopClient.Participant],
            [.. PhoneClient.Tools, .. LaptopClient.Tools], PhoneClient.Id, Guid.NewGuid(), prompt);
    }

    // a call as the model writes it, the tool by function name and arguments as json values
    public ToolCall Call(string functionName, params (string Name, string Json)[] arguments)
    {
        var tool = PhoneClient.Tools.Concat(LaptopClient.Tools).Single(t => t.Name == functionName);
        return new ToolCall(tool.ToolId, arguments.Select(a => new ToolCallArgument(a.Name, ArgumentSourceParser.Parse(a.Json))).ToList());
    }

    // battery level on the phone, a notification on the laptop with it, then a file on the phone
    public AgentRun ApprovedBatteryRun()
    {
        var run = Start();
        run.CreatePlan(
        [
            Call("Battery.GetLevel"),
            Call("Notifications.Notify", ("message", "\"battery {{result:1}}%\"")),
            Call("FileTools.SaveFile", ("path", "\"/battery.txt\""), ("content", "\"level {{result:1}}\""))
        ]);
        run.ApprovePlan(PhoneClient.Id);
        run.ClearDomainEvents();
        return run;
    }

    public static PlanStep Step(AgentRun run, int number) => run.Plan!.Steps.Single(s => s.Number == number);
}
