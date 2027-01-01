using Dara.Contracts.Errors;

namespace Dara.Clients.Web.Api.Http;

// one sentence for the user per problem code the panel can meet; the detail text of the server is not shown,
// and a code the panel does not know gives the text of the status
public static class ProblemMessages
{
    private static readonly Dictionary<string, string> Sentences = new(StringComparer.Ordinal)
    {
        [CommonErrorCodes.InvalidRequest] = "The server could not read the form. Check the fields and send it again.",
        [CommonErrorCodes.InvalidObjectId] = "The address holds a wrong id.",
        [CommonErrorCodes.AddressNotAllowed] = "This address is in a private network. Only the operator of the server can allow it.",
        [CommonErrorCodes.InvalidActAs] = "The server does not let the panel act for this client.",
        [CommonErrorCodes.AntiforgeryInvalid] = "The form expired. Send it again.",
        [CommonErrorCodes.Forbidden] = "You may not do this.",
        [CommonErrorCodes.CrossSiteRequest] = "The request did not come from the panel page.",
        [CommonErrorCodes.NotFound] = "It does not exist or you cannot see it.",
        [CommonErrorCodes.Conflict] = "The current state does not allow this change.",
        [CommonErrorCodes.AlreadyExists] = "It already exists.",
        [CommonErrorCodes.ConcurrencyConflict] = "It was changed at the same time. Try again.",

        [IdentityErrorCodes.InvalidCredentials] = "Wrong login or password.",
        [IdentityErrorCodes.InvalidPassword] = "The current password is wrong.",
        [IdentityErrorCodes.InvalidRegistrationCode] = "The code is wrong or expired. Create a new one.",
        [IdentityErrorCodes.InvalidLoginCode] = "The code is wrong or expired. Create a new one.",
        [IdentityErrorCodes.InvalidClientKind] = "This client kind is unknown.",
        [IdentityErrorCodes.ClientNotFound] = "This client does not exist.",
        [IdentityErrorCodes.ClientRevoked] = "This client is revoked.",
        [IdentityErrorCodes.MainClient] = "The main client of the account cannot be revoked.",

        [GroupsErrorCodes.InvalidJoinCode] = "The join code is wrong or expired.",
        [GroupsErrorCodes.AlreadyMember] = "The client is already in this group.",
        [GroupsErrorCodes.OwnerCannotLeave] = "The owner cannot leave while the group has other members.",
        [GroupsErrorCodes.OwnerCannotBeRemoved] = "The owner cannot be removed from the group.",
        [GroupsErrorCodes.MemberNotReady] = "The client is not ready in groups yet. Try again in a moment.",
        [GroupsErrorCodes.InvalidChannel] = "This message channel is unknown.",
        [GroupsErrorCodes.AgentNotConfigured] = "Choose an agent configuration in the group settings first.",
        [GroupsErrorCodes.TooManyRunsPlanning] = "The agent still plans your earlier prompts in this group. Wait for a plan or cancel a run.",
        [GroupsErrorCodes.UnknownModelProvider] = "The server does not know this model provider.",
        [GroupsErrorCodes.EndpointNotAccepted] = "This model provider has a fixed address. Leave the endpoint empty.",
        [GroupsErrorCodes.ApiKeyRequired] = "This model provider needs a key. Add one above and choose it.",
        [GroupsErrorCodes.AgentApiKeyInUse] = "A configuration still uses this key.",

        [PluginsErrorCodes.UnknownStorageType] = "The server does not support this storage type.",
        [PluginsErrorCodes.StorageServerInUse] = "The storage server still has plugins.",
        [PluginsErrorCodes.DefaultStorageServer] = "The default storage server cannot be removed.",
        [PluginsErrorCodes.StorageServerScannedRecently] = "The server was scanned a moment ago. Try again in a minute.",
        [PluginsErrorCodes.PluginRejected] = "The file is not a valid plugin.",
        [PluginsErrorCodes.FileTooLarge] = "The file is too large.",
        [PluginsErrorCodes.PluginNameTaken] = "The storage server already has a plugin with this name.",
        [PluginsErrorCodes.ReleaseExists] = "The plugin already has a release with this file.",
        [PluginsErrorCodes.PluginFileMismatch] = "The file on the storage server differs from the release.",
        [PluginsErrorCodes.FileStorageUnavailable] = "The storage server cannot be reached. Try again later.",
        [PluginsErrorCodes.ClientCannotHostPlugins] = "Only a plugin host client can install plugins.",
        [PluginsErrorCodes.ClientNotReady] = "The client is not ready in plugins yet. Try again in a moment.",
        [PluginsErrorCodes.PluginAlreadyInstalled] = "The client already has this plugin.",
        [PluginsErrorCodes.InvalidSettingKind] = "This installation setting kind is unknown.",

        [AuthorizationErrorCodes.RelationNotDeclared] = "The access schema has no such relation.",
        [AuthorizationErrorCodes.RelationNotGrantable] = "This relation cannot be granted here.",
        [AuthorizationErrorCodes.PermissionNotDeclared] = "The access schema has no such permission.",
        [AuthorizationErrorCodes.RelationNotFound] = "This relation does not exist."
    };

    public static string For(string code, int status)
        => Sentences.TryGetValue(code, out var sentence) ? sentence : ForStatus(status);

    public static string ForStatus(int status) => status switch
    {
        0 => "The server cannot be reached.",
        400 => "The server did not accept the request.",
        401 => "You are signed out.",
        403 => "This action is not allowed.",
        404 => "Not found.",
        409 => "The current state does not allow this change.",
        413 => "The file is too large.",
        429 => TooManyRequests(null),
        >= 500 => "The server failed. Try again later.",
        _ => $"The request failed (status {status})."
    };

    // the server says in Retry-After how long the attempts are closed
    public static string TooManyRequests(TimeSpan? retryAfter)
    {
        if (retryAfter is not { } wait || wait <= TimeSpan.Zero)
            return "Too many attempts. Try again in a minute.";

        var seconds = (int)Math.Ceiling(wait.TotalSeconds);
        var minutes = (seconds + 59) / 60;
        return seconds switch
        {
            1 => "Too many attempts. Try again in 1 second.",
            <= 90 => $"Too many attempts. Try again in {seconds} seconds.",
            _ => $"Too many attempts. Try again in {minutes} minutes."
        };
    }
}
