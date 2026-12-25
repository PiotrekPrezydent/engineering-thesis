using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners;

// the optional fields of a configuration as the domain takes them, the same for a new and a changed one
internal static class AgentConfigurationInput
{
    public static ApiKeyId? ToApiKeyId(Guid? apiKeyId)
    {
        return apiKeyId is { } id ? new ApiKeyId(id) : null;
    }

    // a text that is not an absolute address becomes a relative one, so the rule of the endpoint refuses it
    public static Uri? ToEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return null;

        var text = endpoint.Trim();
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) ? uri : new Uri(Uri.EscapeDataString(text), UriKind.Relative);
    }
}
