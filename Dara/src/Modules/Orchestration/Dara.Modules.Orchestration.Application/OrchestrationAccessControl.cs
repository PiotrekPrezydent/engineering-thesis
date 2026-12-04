using Dara.BuildingBlocks.Application.Authorization;

namespace Dara.Modules.Orchestration.Application;

// the names of Orchestration in the graph of relations (ADR-0035, points 12, 15 and 17-19); its policy:
// OrchestrationCompositionRoot.ConfigureAccessControl; the settings of the agent of a group are a function of
// Orchestration on an entity of Groups, so they use the permission of Groups (groups.group:configure)
public static class OrchestrationAccessControl
{
    public const string ModuleName = "orchestration";

    public const string AgentRun = $"{ModuleName}.agent_run";
    public const string ExecutionPlan = $"{ModuleName}.execution_plan";
    public const string FunctionCall = $"{ModuleName}.function_call";
    public const string ParticipantTool = $"{ModuleName}.participant_tool";

    // the client of Identity (a participant is the client of the same id), the group of Groups and the installation of
    // Plugins (a tool comes from one)
    public const string IdentityClient = "identity.client";
    public const string ClientActor = "actor";
    public const string GroupsGroup = "groups.group";
    public const string GroupReader = "reader";
    public const string PluginsInstallation = "plugins.plugin_installation";
    public const string InstallationOwner = "owner";
    public const string InstallationAuthorized = "authorized";
    public const string InstallationViewer = "viewer";
}

public sealed class AgentRunResource : IAccessResource
{
    public static string ResourceType => OrchestrationAccessControl.AgentRun;
}

public sealed record AgentRunRelation : ResourceRelation<AgentRunResource>
{
    // the participant whose message started the run: decides its plan (ADR-0030)
    public static readonly AgentRunRelation Author = new("author");

    // follows the run: every reader of its group
    public static readonly AgentRunRelation Viewer = new("viewer");

    // the group whose agent runs it
    public static readonly AgentRunRelation Creator = new("creator");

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
    public static readonly ExecutionPlanRelation Approver = new("approver");
    public static readonly ExecutionPlanRelation Viewer = new("viewer");

    // the run that made the plan
    public static readonly ExecutionPlanRelation Creator = new("creator");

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
    // reports the result of the call: whoever executes its tool
    public static readonly FunctionCallRelation Executor = new("executor");
    public static readonly FunctionCallRelation Viewer = new("viewer");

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
    public static readonly ParticipantToolRelation Owner = new("owner");

    // uses the tool in plans
    public static readonly ParticipantToolRelation Authorized = new("authorized");
    public static readonly ParticipantToolRelation Viewer = new("viewer");

    // the client that runs the tool
    public static readonly ParticipantToolRelation Executor = new("executor");

    // the installation of Plugins the tool comes from
    public static readonly ParticipantToolRelation Parent = new("parent");

    private ParticipantToolRelation(string value) : base(value) { }
}

public sealed record ParticipantToolPermission : ResourcePermission<ParticipantToolResource>
{
    public static readonly ParticipantToolPermission Read = new("read");
    public static readonly ParticipantToolPermission Use = new("use");
    public static readonly ParticipantToolPermission Execute = new("execute");
    public static readonly ParticipantToolPermission ManageAccess = new(AccessCodes.ManageAccess);

    private ParticipantToolPermission(string action) : base(action) { }
}
