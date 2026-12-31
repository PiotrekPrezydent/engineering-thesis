using Dara.Api.Authorization;
using Dara.Api.IntegrationTests.Hosting;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.AccessControl;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Clients.Queries.GetAccountClients;
using Dara.Modules.Identity.Application.Users.Commands.RegisterUser;
using Dara.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Api.IntegrationTests;

// a module saves an object at once and Authorization learns its relations from a message a moment later; a caller that asks
// in between must not hear that its own object does not exist
public class RelationOnItsWayTests
{
    // the message waits in the outbox of the module, then in the inbox of Authorization
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CheckWaitsForARelationThatIsOnItsWay(bool leftItsModule)
    {
        var modules = HostModules.Create();
        // the host does not start, so the queues move only when the test starts their workers
        await using var host = TestHost.CreateBuilder(TestHost.DefaultSettings(), modules).Build();
        await using var scope = host.Services.CreateAsyncScope();
        var caller = await RegisterAsync(scope.ServiceProvider.GetRequiredService<IIdentityModule>());
        if (leftItsModule)
            await RunAsync(modules.Identity);

        var pauses = 0;
        var checker = new PermissionChecker(
            scope.ServiceProvider.GetRequiredService<IAuthorizationModule>(),
            host.Services.GetRequiredService<RelationMessages>(),
            new PauseClock(async () =>
            {
                pauses++;
                await RunAsync(modules.Identity);
                await RunAsync(modules.Authorization);
            }));

        Assert.Null(await checker.CheckAsync(caller, IdentityAuth.User, IdentityAuth.Permissions.ManageUser, caller.UserId, TestContext.Current.CancellationToken));
        Assert.Equal(1, pauses);

        // nothing is on its way any more, so a stranger hears no at once
        var stranger = new ActingClient(Guid.NewGuid(), Guid.NewGuid());
        Assert.NotNull(await checker.CheckAsync(stranger, IdentityAuth.User, IdentityAuth.Permissions.ManageUser, caller.UserId, TestContext.Current.CancellationToken));
        Assert.Equal(1, pauses);
    }

    // a new account and its main client
    private static async Task<ActingClient> RegisterAsync(IIdentityModule identity)
    {
        var userId = await identity.ExecuteCommandAsync<RegisterUserCommand, Guid>(new RegisterUserCommand("anna", "anna@example.test", TestHost.Password));
        var clients = await identity.ExecuteQueryAsync<GetAccountClientsQuery, List<ClientDto>>(new GetAccountClientsQuery(userId, IncludeRevoked: false));
        return new ActingClient(Assert.Single(clients).ClientId, userId);
    }

    // the queues of the module until they are empty
    private static async Task RunAsync(IModuleCompositionRoot module)
    {
        await using var scope = module.CreateAsyncScope();
        var workers = scope.ServiceProvider.GetServices<IHostedService>().ToList();
        foreach (var worker in workers)
            await worker.StartAsync(TestContext.Current.CancellationToken);

        await module.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);
        foreach (var worker in workers)
            await worker.StopAsync(TestContext.Current.CancellationToken);
    }

    // a wait takes as long as the work the test does in it
    private sealed class PauseClock(Func<Task> work) : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await work();
                }
                finally
                {
                    // also after a failure, or the wait would never end
                    callback(state);
                }
            });
            return base.CreateTimer(_ => { }, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }
}
