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

// the authorization module alone with its inbox and internal commands loops and the definition of a module "Test" in
// the services of the host; the events of the modules are published on the bus by the tests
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
        services.AddSingleton<IModuleAuthorizationDefinition>(TestDefinition.Instance);
        Root.Initialize(services, EventBus);

        _services = services.BuildServiceProvider();
        _workers = _services.GetServices<IHostedService>().ToList();
    }

    // started like the generic host starts it: StartingAsync of every lifecycle service (the schema, written in memory),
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

// a module "Test": clients that call (the caller type), folders with an owner client (who edits and manages access),
// viewers (who read; "*" for a public folder) and items in folders (whoever reads the folder reads its items)
public sealed record TestDefinition(IReadOnlyList<RelationDefinition> Relations) : IModuleAuthorizationDefinition
{
    public static readonly EntityTypeDefinition Client = new("test.client") { IsCaller = true };
    public static readonly EntityTypeDefinition Folder = new("test.folder");
    public static readonly EntityTypeDefinition Item = new("test.item");

    public static readonly PermissionDefinition ReadFolder = new("test.folder:read", Folder);
    public static readonly PermissionDefinition EditFolder = new("test.folder:edit", Folder);
    public static readonly PermissionDefinition ManageFolderAccess = new(Folder.ManageAccessPermissionCode, Folder);
    public static readonly PermissionDefinition ReadItem = new("test.item:read", Item);

    public static readonly RoleDefinition ClientActor = new("test.client#actor", Client, []) { HeldBySelf = true };
    public static readonly RoleDefinition FolderViewer = new("test.folder#viewer", Folder, [ReadFolder]);
    public static readonly RoleDefinition FolderEditor = new("test.folder#editor", Folder, [EditFolder]) { Subordinates = [FolderViewer] };
    public static readonly RoleDefinition FolderOwner = new("test.folder#owner", Folder, [ManageFolderAccess])
    {
        Subordinates = [FolderEditor],
        ManageableRoleCodes = ["test.folder#owner", "test.folder#editor", "test.folder#viewer"]
    };
    public static readonly RoleDefinition ItemViewer = new("test.item#viewer", Item, [ReadItem]);

    public static readonly RelationDefinition Owner = new("owner", Folder, Client) { Passes = [new RolePass(ClientActor, FolderOwner)] };
    public static readonly RelationDefinition Viewer = new("viewer", Folder, Client) { Grants = [FolderViewer] };
    public static readonly RelationDefinition InFolder = new("folder", Item, Folder) { Passes = [new RolePass(FolderViewer, ItemViewer)] };

    public static readonly TestDefinition Instance = new([Owner, Viewer, InFolder]);

    public string ModuleName => "Test";
    public IEnumerable<EntityTypeDefinition> GetEntityTypes() => [Client, Folder, Item];
    public IEnumerable<PermissionDefinition> GetPermissions() => [ReadFolder, EditFolder, ManageFolderAccess, ReadItem];
    public IEnumerable<RoleDefinition> GetRoles() => [ClientActor, FolderOwner, FolderEditor, FolderViewer, ItemViewer];
    public IEnumerable<RelationDefinition> GetRelations() => Relations;
}
