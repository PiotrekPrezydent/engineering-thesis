using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ExecutionPlans;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using static Dara.Testing.TestTime;
using static Dara.Modules.Groups.UnitTests.GroupsSamples;

namespace Dara.Modules.Groups.UnitTests.AgentRuns;

// a run of the phone owner in a group with the laptop, started with the tools of both
internal sealed class RunSamples
{
    public SampleClient PhoneClient { get; } = Phone;
    public SampleClient LaptopClient { get; } = Laptop;
    public AgentOwner AgentOwner { get; }
    public AgentConfiguration Configuration { get; }
    public Group Group { get; }

    public RunSamples()
    {
        AgentOwner = AgentOwner.Create(PhoneClient.Member.UserId);
        var apiKey = AgentOwner.AddApiKey(new ApiKeyId(Guid.NewGuid()), "my key", "google", new EncryptedApiKey("encrypted"));
        Configuration = AgentOwner.AddConfiguration("home agent", "google", "gemini-2.5-flash", apiKey.Id, null, "be short");

        Group = GroupOf(PhoneClient, LaptopClient);
        Group.ChooseAgent(PhoneClient.Id, AgentOwner, Configuration.Id);
    }

    public GroupMessage Prompt(string text = "tell me the battery level")
    {
        return Group.SendMessage(PhoneClient.Member, MessageChannel.Agent, text, Now);
    }

    public AgentRun Start()
    {
        return StartWith(PhoneClient, LaptopClient);
    }

    // only the given clients are connected
    public AgentRun StartWith(params SampleClient[] connected)
    {
        return Group.StartAgentRun(Prompt(), PhoneClient.Member, AgentOwner.TakeSnapshot(Configuration.Id),
            connected.Select(c => c.Snapshot).ToList(), 0, Now);
    }

    // a call as the model writes it, the tool by function name and arguments as json values
    public ToolCall Call(string functionName, params (string Name, string Json)[] arguments)
    {
        var tool = PhoneClient.Snapshot.Tools.Concat(LaptopClient.Snapshot.Tools).Single(t => t.ToolId.MethodKey == functionName);
        return new ToolCall(tool.ToolId, arguments.Select(a => new ToolCallArgument(a.Name, ArgumentSourceParser.Parse(a.Json))).ToList());
    }

    public AgentRun ApprovedRun(params ToolCall[] calls)
    {
        var run = Start();
        run.CreatePlan(calls, TokenUsage.None, Now);
        run.ApprovePlan(PhoneClient.Id, Now);
        run.ClearDomainEvents();
        return run;
    }

    // battery level on the phone, a notification on the laptop with it, then a file on the phone
    public AgentRun ApprovedBatteryRun()
    {
        return ApprovedRun(
            Call("Battery.GetLevel"),
            Call("Notifications.Notify", ("message", "\"battery {{result:1}}%\"")),
            Call("FileTools.SaveFile", ("path", "\"/battery.txt\""), ("content", "\"level {{result:1}}\"")));
    }

    public static PlanStep Step(AgentRun run, int number) => run.Plan!.Steps.Single(s => s.Number == number);

    // what the handler does with the results of the calls that completed before
    public static MemberToolCall? Request(AgentRun run, int number, params MemberToolCall[] completed)
    {
        return run.RequestStep(Step(run, number).ToolCallId, completed.ToDictionary(c => c.Id, c => c.ResultJson!), Now);
    }

    // the device answers and the end of the call reaches the run
    public static void Complete(AgentRun run, MemberToolCall call, string? resultJson)
    {
        call.Complete(call.MemberId, [call.MemberId], true, resultJson, null, Now);
        End(run, call);
    }

    public static void End(AgentRun run, MemberToolCall call) => run.EndStep(call.Id, call.Status, call.FailureReason, Now);
}
