using Dara.Api.Common.Seeding;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.CreateClientRegistrationCode;
using Dara.Modules.Identity.Application.RegisterClient;
using Dara.Modules.Identity.Application.RegisterUser;

namespace Dara.Api.Modules.Identity.Seeding;

// an account (there is no registration endpoint yet); the id of the key is the user id
[ManifestType("Users")]
public sealed record User(string Login, string Email, string Password) : IManifestType;

// a client registered like an app does it: the panel of the account creates a registration code and the client
// registers itself with it; Type is the name of a client type (Pc, Phone, Watch, ...); the id is the client id
[ManifestType("Clients")]
public sealed record Client(Ref<User> Account, string Name, string Type) : IManifestType;

public sealed class UserSeedHandler(IIdentityModule identityModule) : IManifestDeclarationHandler<User>
{
    public Task<Guid> HandleAsync(User value, SeedContext context, CancellationToken cancellationToken)
    {
        return identityModule.ExecuteCommandAsync<RegisterUserCommand, Guid>(new RegisterUserCommand(value.Login, value.Email, value.Password));
    }
}

public sealed class ClientSeedHandler(IIdentityModule identityModule) : IManifestDeclarationHandler<Client>
{
    public async Task<Guid> HandleAsync(Client value, SeedContext context, CancellationToken cancellationToken)
    {
        var code = await identityModule.ExecuteCommandAsync<CreateClientRegistrationCodeCommand, ClientCodeResult>(
            new CreateClientRegistrationCodeCommand(value.Account.Id));
        var tokens = await identityModule.ExecuteCommandAsync<RegisterClientCommand, ClientTokensResult>(
            new RegisterClientCommand(code.Code!, value.Type, value.Name));

        if (!tokens.Succeeded)
            throw new InvalidOperationException($"the client {value.Name} was not registered: {tokens.Error}");

        return tokens.ClientId;
    }
}
