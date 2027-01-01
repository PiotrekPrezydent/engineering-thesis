namespace Dara.Contracts.Errors;

// the "code" of a refused request about groups, agent runs, tool calls and the agent settings of an account
public static class GroupsErrorCodes
{
    // 403, the join code is wrong or expired
    public const string InvalidJoinCode = "invalid_join_code";
    // 409, the client is already in the group
    public const string AlreadyMember = "already_member";
    // 409, the owner stays as long as the group has other members
    public const string OwnerCannotLeave = "owner_cannot_leave";
    // 409, the owner cannot be removed from its own group
    public const string OwnerCannotBeRemoved = "owner_cannot_be_removed";
    // 409, the client registered a moment ago and groups do not know it yet, it tries again shortly
    public const string MemberNotReady = "member_not_ready";
    // 400, the channel of a message is not one of MessageChannels
    public const string InvalidChannel = "invalid_channel";

    // 409, a prompt in a group without a chosen agent configuration, the message is not saved
    public const string AgentNotConfigured = "agent_not_configured";
    // 409, the model still plans as many prompts of the author in the group as one member may have, the message is not saved
    public const string TooManyRunsPlanning = "too_many_runs_planning";
    // 400, an api key or an agent configuration names a provider the server does not have
    public const string UnknownModelProvider = "unknown_model_provider";
    // 400, an agent configuration has an endpoint, but its provider answers only at its own address
    public const string EndpointNotAccepted = "endpoint_not_accepted";
    // 400, an agent configuration has no api key, but its provider does not work without one
    public const string ApiKeyRequired = "api_key_required";
    // 409, an agent configuration still uses the api key
    public const string AgentApiKeyInUse = "agent_api_key_in_use";

    // 409, the tool call already ended, so it takes no result and no rejection
    public const string ToolCallNotAwaiting = "tool_call_not_awaiting";
    // 400, the result is not json or is above ToolCallResultLimits
    public const string InvalidToolCallResult = "invalid_tool_call_result";
}
