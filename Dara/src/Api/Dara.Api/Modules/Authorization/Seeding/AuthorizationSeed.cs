using Dara.Api.Common.Seeding;
using Dara.Api.Modules.Identity.Seeding;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Application.RoleAssignments.AssignServerAdmin;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.GetClients;

namespace Dara.Api.Modules.Authorization.Seeding;

// the administrator of the server: Authorization.ServerAdmin on every resource for the panel client of the account (so
// it acts through the panel, a client has only its own roles); the only role above all others, nobody grants it
// through the api; the id of the key is the panel client id
[ManifestType("ServerAdmins")]
public sealed record ServerAdmin(Ref<User> Account) : IManifestType;

public sealed class ServerAdminSeedHandler(IIdentityModule identityModule, IAuthorizationModule authorizationModule) : IManifestDeclarationHandler<ServerAdmin>
{
    public async Task<Guid> HandleAsync(ServerAdmin value, SeedContext context, CancellationToken cancellationToken)
    {
        var panelClientId = await identityModule.ExecuteQueryAsync<GetPanelClientIdQuery, Guid?>(new GetPanelClientIdQuery(value.Account.Id))
            ?? throw new InvalidOperationException($"the account {value.Account.Key} has no panel client");

        await authorizationModule.ExecuteCommandAsync(new AssignServerAdminCommand(panelClientId));
        return panelClientId;
    }
}
