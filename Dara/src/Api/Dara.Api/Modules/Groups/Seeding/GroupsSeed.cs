using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Identity.Seeding;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.Groups.CreateNewGroup;
using Dara.Modules.Groups.Application.Groups.JoinToGroup;

namespace Dara.Api.Modules.Groups.Seeding;

// a group owned and joined by clients (a member is a client), each member joins with the join code; the id is the group id
[ManifestType("Groups")]
public sealed record Group(string Name, string JoinCode, Ref<Client> Owner, IReadOnlyList<Ref<Client>> Members) : IManifestType;

public sealed class GroupSeedHandler(IGroupsModule groupsModule) : IManifestDeclarationHandler<Group>
{
    public async Task<Guid> HandleAsync(Group value, SeedContext context, CancellationToken cancellationToken)
    {
        var groupId = await groupsModule.ExecuteCommandAsync<CreateNewGroupCommand, Guid>(new CreateNewGroupCommand(value.Owner.Id, value.Name, value.JoinCode));

        foreach (var member in value.Members)
            await groupsModule.ExecuteCommandAsync(new JoinToGroupCommand(groupId, member.Id, value.JoinCode));

        return groupId;
    }
}
