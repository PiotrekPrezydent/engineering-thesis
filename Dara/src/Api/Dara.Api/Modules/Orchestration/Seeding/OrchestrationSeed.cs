using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Groups.Seeding;
using Dara.Modules.Orchestration.Application;
using Dara.Modules.Orchestration.Application.Groups.EditApiKey;
using Dara.Modules.Orchestration.Application.Groups.EditChatClientProviderName;
using Dara.Modules.Orchestration.Application.Groups.EditClientModelName;

namespace Dara.Api.Modules.Orchestration.Seeding;

// agent settings of a group, set by its owner; an empty api key makes every prompt fail before a provider call, the
// key comes from $env: and is never logged; the id of the key is the group id
[ManifestType("GroupAgentSettings")]
public sealed record GroupAgentSettings(Ref<Group> Group, string Provider, string Model, string ApiKey) : IManifestType;

public sealed class GroupAgentSettingsSeedHandler(IOrchestrationModule orchestrationModule) : IManifestDeclarationHandler<GroupAgentSettings>
{
    public async Task<Guid> HandleAsync(GroupAgentSettings value, SeedContext context, CancellationToken cancellationToken)
    {
        var groupId = value.Group.Id;
        var ownerId = context.ValueOf(value.Group).Owner.Id;

        await orchestrationModule.ExecuteCommandAsync(new EditChatClientProviderNameCommand(groupId, ownerId, value.Provider));
        await orchestrationModule.ExecuteCommandAsync(new EditClientModelNameCommand(groupId, ownerId, value.Model));
        await orchestrationModule.ExecuteCommandAsync(new EditApiKeyCommand(groupId, ownerId, value.ApiKey));
        return groupId;
    }
}
