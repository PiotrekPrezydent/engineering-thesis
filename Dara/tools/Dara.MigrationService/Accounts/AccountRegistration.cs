using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Users.Commands.RegisterUser;
using Dara.Modules.Identity.Infrastructure;

namespace Dara.MigrationService.Accounts;

// adds an account with the command of the identity module, so its rules hold here too (login, e-mail, password) and the
// main client, its session and the events are saved with the account. The workers of the module do not run here: the api
// takes the events from the outbox, at once when it starts or within its idle time when it runs
public static class AccountRegistration
{
    public static async Task RegisterAsync(NewAccount account, string password, IConfiguration configuration)
    {
        await using var identity = new IdentityCompositionRoot();
        identity.Initialize(configuration, new InMemoryEventBus(), AuthorizationCompositionRoot.GetBuilder());

        await using var scope = identity.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IIdentityModule>()
            .ExecuteCommandAsync<RegisterUserCommand, Guid>(new RegisterUserCommand(account.Login, account.Email, password));
    }
}
