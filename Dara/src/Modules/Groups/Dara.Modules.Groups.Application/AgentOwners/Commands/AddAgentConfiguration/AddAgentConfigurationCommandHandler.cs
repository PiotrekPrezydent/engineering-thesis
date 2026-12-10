using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Groups.Domain.AgentOwners;

namespace Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;

// the first key or configuration of an account creates its agent owner; the rules of the key and the endpoint are in it
public class AddAgentConfigurationCommandHandler : ICommandHandler<AddAgentConfigurationCommand, Guid>
{
    private readonly IAgentOwnerRepository _owners;

    public AddAgentConfigurationCommandHandler(IAgentOwnerRepository owners)
    {
        _owners = owners;
    }

    public async Task<Guid> HandleAsync(AddAgentConfigurationCommand command)
    {
        var userId = new UserId(command.UserId);
        var owner = await _owners.FindByIdAsync(userId);
        if (owner is null)
        {
            owner = AgentOwner.Create(userId);
            await _owners.AddAsync(owner);
        }

        var configuration = owner.AddConfiguration(command.Name, command.ProviderName, command.ModelName, ToApiKeyId(command.ApiKeyId),
            ToEndpoint(command.Endpoint), command.SystemPrompt);
        return configuration.Id.Value;
    }

    internal static ApiKeyId? ToApiKeyId(Guid? apiKeyId)
    {
        return apiKeyId is { } id ? new ApiKeyId(id) : null;
    }

    // a text that is not an absolute address becomes a relative one, so the rule of the endpoint refuses it
    internal static Uri? ToEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            return null;

        var text = endpoint.Trim();
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) ? uri : new Uri(Uri.EscapeDataString(text), UriKind.Relative);
    }
}
