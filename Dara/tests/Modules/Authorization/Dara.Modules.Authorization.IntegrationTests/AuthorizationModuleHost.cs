using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Modules.Authorization.IntegrationTests;

// the authorization module alone with its inbox and internal commands loops and the access schemas of a module
// "identity" (the caller type) and a module "test" in the services of the host; the events of the modules are published on the bus by the tests
public class AuthorizationModuleHost : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly ServiceProvider _services;
    private readonly IReadOnlyList<IHostedService> _workers;

    public InMemoryEventBus EventBus { get; } = new();

    public AuthorizationCompositionRoot Root { get; } = new();

    private AuthorizationModuleHost()
    {
        var services = new ServiceCollection();
        foreach (var module in TestAccess.Modules)
            services.AddSingleton(module);
        Root.Initialize(services, EventBus);

        _services = services.BuildServiceProvider();
        _workers = _services.GetServices<IHostedService>().ToList();
    }

    // started like the generic host starts it: StartingAsync of every lifecycle service (the schema, built in memory),
    // then StartAsync of every hosted service
    public static async Task<AuthorizationModuleHost> StartAsync(CancellationToken cancellationToken)
    {
        var host = new AuthorizationModuleHost();
        foreach (var worker in host._workers.OfType<IHostedLifecycleService>())
            await worker.StartingAsync(cancellationToken);

        foreach (var worker in host._workers)
            await worker.StartAsync(cancellationToken);

        return host;
    }

    // every call has its own scope, like a call of the api
    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAuthorizationModule>().ExecuteCommandAsync(command);
    }

    public async Task<TResult> QueryAsync<TQuery, TResult>(TQuery query) where TQuery : IQuery<TResult>
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAuthorizationModule>().ExecuteQueryAsync<TQuery, TResult>(query);
    }

    // reads module state that the module api has no query for
    public async Task<TResult> ReadAsync<TResult>(Func<IReadModel, TResult> read)
    {
        await using var scope = Root.CreateAsyncScope();
        return read(scope.ServiceProvider.GetRequiredService<IReadModel>());
    }

    public async Task WaitUntilAsync(Func<IReadModel, bool> condition, string description)
    {
        using var timeoutCts = new CancellationTokenSource(Timeout);
        while (!await ReadAsync(condition))
        {
            try
            {
                await Task.Delay(20, timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"not met within {Timeout.TotalSeconds} s: {description}");
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);

        await _services.DisposeAsync();
    }
}

// a module "identity" with the caller type (a client acts only as itself here) and a module "test": folders with an
// owner client (who edits and manages access), viewers granted through the api (who read) and items in folders
// (whoever reads the folder reads its items)
public static class TestAccess
{
    public const string Client = "identity.client", Folder = "test.folder", Item = "test.item";

    public static readonly ModuleAccessSchema Identity = new("identity",
    [
        new ResourceSchema(Client, [], [new PermissionSchema($"{Client}:act_as", [PermissionTerm.Self])], $"{Client}:act_as")
    ]);

    public static ModuleAccessSchema Test(bool withViewer = true) => new("test",
    [
        new ResourceSchema(Folder,
            withViewer ? [new RelationSchema("owner", Client), new RelationSchema("viewer", Client, Grantable: true)] : [new RelationSchema("owner", Client)],
            [
                new PermissionSchema($"{Folder}:read", withViewer ? [PermissionTerm.Of("owner"), PermissionTerm.Of("viewer")] : [PermissionTerm.Of("owner")]),
                new PermissionSchema($"{Folder}:edit", [PermissionTerm.Of("owner")]),
                new PermissionSchema($"{Folder}:manage_access", [PermissionTerm.Of("owner")])
            ]),
        new ResourceSchema(Item, [new RelationSchema("folder", Folder)],
            [new PermissionSchema($"{Item}:read", [PermissionTerm.Arrow("folder", $"{Folder}:read")])])
    ]);

    public static IReadOnlyList<ModuleAccessSchema> Modules { get; } = [Identity, Test()];
}