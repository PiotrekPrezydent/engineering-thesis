using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Orchestration.Application;

// the names of Orchestration in the graph of relations; its policy: OrchestrationCompositionRoot.ConfigureAccessControl.
// The hierarchy goes through parent: a group of Groups holds runs, a run holds its plan, a plan holds its function calls;
// a call runs a tool of a participant, and a tool comes from an installation of Plugins. The settings of the agent of a
// group are a function of Orchestration on an entity of Groups, so they use the permission of Groups
// (GroupsAccess.GroupConfigure)
public static class OrchestrationAccessControl
{
    public const string ModuleName = "orchestration";

    public const string AgentRun = $"{ModuleName}.agent_run";
    public const string ExecutionPlan = $"{ModuleName}.execution_plan";
    public const string FunctionCall = $"{ModuleName}.function_call";
    public const string ParticipantTool = $"{ModuleName}.participant_tool";
}

public sealed class AgentRunResource : IAccessResource
{
    public static string ResourceType => OrchestrationAccessControl.AgentRun;
}

public sealed record AgentRunRelation : ResourceRelation<AgentRunResource>
{
    // the client whose message started the run: decides its plan
    public static readonly AgentRunRelation Author = new("author");

    // the group whose agent runs it
    public static readonly AgentRunRelation Parent = new("parent");

    private AgentRunRelation(string value) : base(value) { }
}

public sealed record AgentRunPermission : ResourcePermission<AgentRunResource>
{
    public static readonly AgentRunPermission Read = new("read");
    public static readonly AgentRunPermission DecidePlan = new("decide_plan");

    private AgentRunPermission(string action) : base(action) { }
}

public sealed class ExecutionPlanResource : IAccessResource
{
    public static string ResourceType => OrchestrationAccessControl.ExecutionPlan;
}

public sealed record ExecutionPlanRelation : ResourceRelation<ExecutionPlanResource>
{
    // the run that made the plan
    public static readonly ExecutionPlanRelation Parent = new("parent");

    private ExecutionPlanRelation(string value) : base(value) { }
}

public sealed record ExecutionPlanPermission : ResourcePermission<ExecutionPlanResource>
{
    public static readonly ExecutionPlanPermission Read = new("read");
    public static readonly ExecutionPlanPermission Approve = new("approve");

    private ExecutionPlanPermission(string action) : base(action) { }
}

public sealed class FunctionCallResource : IAccessResource
{
    public static string ResourceType => OrchestrationAccessControl.FunctionCall;
}

public sealed record FunctionCallRelation : ResourceRelation<FunctionCallResource>
{
    // the plan the call is a step of
    public static readonly FunctionCallRelation Parent = new("parent");

    // the tool of a participant the call runs
    public static readonly FunctionCallRelation Tool = new("tool");

    private FunctionCallRelation(string value) : base(value) { }
}

public sealed record FunctionCallPermission : ResourcePermission<FunctionCallResource>
{
    public static readonly FunctionCallPermission Read = new("read");
    public static readonly FunctionCallPermission ReportResult = new("report_result");

    private FunctionCallPermission(string action) : base(action) { }
}

public sealed class ParticipantToolResource : IAccessResource
{
    public static string ResourceType => OrchestrationAccessControl.ParticipantTool;
}

public sealed record ParticipantToolRelation : ResourceRelation<ParticipantToolResource>
{
    // the client that runs the tool
    public static readonly ParticipantToolRelation Executor = new("executor");

    // the installation of Plugins the tool comes from
    public static readonly ParticipantToolRelation Parent = new("parent");

    private ParticipantToolRelation(string value) : base(value) { }
}

public sealed record ParticipantToolPermission : ResourcePermission<ParticipantToolResource>
{
    public static readonly ParticipantToolPermission Read = new("read");

    // uses the tool in plans
    public static readonly ParticipantToolPermission Use = new("use");
    public static readonly ParticipantToolPermission Execute = new("execute");

    private ParticipantToolPermission(string action) : base(action) { }
}