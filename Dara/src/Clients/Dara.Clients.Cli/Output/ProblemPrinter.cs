using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Session;
using Dara.Contracts.Errors;

namespace Dara.Clients.Cli.Output;

// a refused request as error <status> <code>: <detail> with the broken rule, the problems of a plugin file, a hint
// recognized by the code and the trace id for the logs of the server; a refused sign-in gets the same hints
public sealed class ProblemPrinter(ConsoleOutput output)
{
    public const string SignInHint = "register <code> for a new client or login <code> (the code comes from the account panel)";

    public void Print(DaraApiException problem)
    {
        var lines = new List<string>
        {
            $"error {(int)problem.StatusCode} {problem.Code ?? problem.StatusCode.ToString()}: {problem.Detail ?? problem.StatusCode.ToString()}"
        };
        if (problem.Rule != null)
            lines.Add($"  rule: {problem.Rule}");
        lines.AddRange(problem.Problems.Select(p => $"  - {p}"));
        if (Hint(problem.Code, problem.RetryAfter) is { } hint)
            lines.Add($"  {hint}");
        if (problem.TraceId != null)
            lines.Add($"  trace id {problem.TraceId}");

        output.Error(string.Join(Environment.NewLine, lines));
    }

    // the account and the client, or "Registration" or "Sign-in" refused with the code of the problem; false when refused
    public bool PrintSignIn(string what, SignInResult result)
    {
        if (result.Succeeded)
        {
            output.Line($"Signed in: account {result.UserId}, client {result.ClientId}");
            return true;
        }

        var code = result.ErrorCode is null ? "" : $" ({result.ErrorCode})";
        output.Error($"{what} refused{code}: {result.Error}{Environment.NewLine}  {Hint(result.ErrorCode, result.RetryAfter) ?? SignInHint}");
        return false;
    }

    private static string? Hint(string? code, TimeSpan? retryAfter)
    {
        return code switch
        {
            IdentityErrorCodes.InvalidRegistrationCode =>
                "the code is wrong, used or expired: get a new registration code in the account panel",
            IdentityErrorCodes.InvalidLoginCode =>
                "the code is wrong, used or expired: get a new login code of this client in the account panel",
            IdentityErrorCodes.InvalidClientKind => "the server does not register this kind of client",
            IdentityErrorCodes.ClientRevoked => "this client was revoked: register <code> with a new registration code",
            IdentityErrorCodes.InvalidPassword => "the password is wrong",
            IdentityErrorCodes.InvalidCredentials => "the login or the password is wrong",
            IdentityErrorCodes.ClientNotFound => "no such client in the account: clients lists them",
            IdentityErrorCodes.MainClient => "the main client of an account cannot be revoked",
            IdentityErrorCodes.RefreshInvalid or IdentityErrorCodes.RefreshExpired or IdentityErrorCodes.RefreshReused
                or IdentityErrorCodes.RefreshRevoked => $"the session is over: {SignInHint}",
            CommonErrorCodes.InvalidActAs => "this client cannot act for that one: as off goes back to this client",
            CommonErrorCodes.Forbidden =>
                "no relation allows it: act for a client that has one (as <clientId>) or get a relation (access mine shows yours)",
            CommonErrorCodes.NotFound => "it does not exist or you have no access to it",
            CommonErrorCodes.InvalidObjectId => "an id in the request is not valid",
            CommonErrorCodes.AddressNotAllowed => "the address is in a private network: the operator of the server can allow it",
            CommonErrorCodes.InvalidRequest => "the server could not read the request: check the values of the command",
            CommonErrorCodes.TooManyRequests => retryAfter is { } pause
                ? $"too many tries: repeat it in {Math.Max(1, Math.Ceiling(pause.TotalSeconds)):0} s"
                : "too many tries: wait a moment and repeat it",
            CommonErrorCodes.ConcurrencyConflict => "it changed in the meantime: read it again and repeat",
            GroupsErrorCodes.AgentNotConfigured =>
                "the group has no agent: group agent set <groupId> <configurationId> (configurations are made in the panel)",
            GroupsErrorCodes.TooManyRunsPlanning =>
                "the model still plans your earlier prompts in this group: wait for a plan or stop one with run cancel <agentRunId>",
            GroupsErrorCodes.AgentApiKeyInUse => "an agent configuration uses this key: change the configuration in the panel",
            GroupsErrorCodes.MemberNotReady => "a member of the group is not ready yet: try again in a moment",
            GroupsErrorCodes.InvalidJoinCode => "the join code is wrong or expired: the owner makes a new one with group join-code",
            GroupsErrorCodes.OwnerCannotLeave => "the owner cannot leave the group, only delete it",
            GroupsErrorCodes.ToolCallNotAwaiting => "the tool call does not wait any more (done, timed out or cancelled)",
            PluginsErrorCodes.ClientCannotHostPlugins => "only a client of the kind PluginHost hosts plugins",
            PluginsErrorCodes.PluginRejected => "the file is not a plugin the server takes, see the problems above",
            PluginsErrorCodes.FileStorageUnavailable => "the file server of the plugin does not answer",
            PluginsErrorCodes.StorageServerInUse => "plugins keep their files on this server: remove them first",
            PluginsErrorCodes.StorageServerScannedRecently => "the file server was scanned a moment ago: try again in a minute",
            PluginsErrorCodes.PluginAlreadyInstalled => "the plugin is already installed on this client: installs lists it",
            _ => null
        };
    }
}
