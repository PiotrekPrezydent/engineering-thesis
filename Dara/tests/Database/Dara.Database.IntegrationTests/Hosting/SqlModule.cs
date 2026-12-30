using System.Security.Cryptography;
using Dara.BuildingBlocks.Application;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Database.IntegrationTests.Hosting;

// one module on a database of SQL Server, put together like in the api; the others stay in memory and only define their part of
// the relation graph. The workers run only when a test starts them
public sealed class SqlModule : IAsyncDisposable
{
    private readonly IdentityCompositionRoot _identity;
    private readonly GroupsCompositionRoot _groups;
    private readonly PluginsCompositionRoot _plugins;
    private readonly AuthorizationCompositionRoot _authorization;
    private readonly Type _moduleInterface;
    private IReadOnlyList<IHostedService> _workers = [];

    private SqlModule(SqlDatabase database)
    {
        Database = database;
        _identity = new(new IdentityOptions { PasswordHashIterations = 1000 }) { Database = MemoryUnlessTested("Identity") };
        _groups = new(new NoConnections()) { Database = MemoryUnlessTested("Groups") };
        _plugins = new() { Database = MemoryUnlessTested("Plugins") };
        _authorization = new() { Database = MemoryUnlessTested("Authorization") };
        (Root, _moduleInterface) = database.Module.Name switch
        {
            "Identity" => ((IModuleCompositionRoot)_identity, typeof(IIdentityModule)),
            "Groups" => (_groups, typeof(IGroupsModule)),
            "Plugins" => (_plugins, typeof(IPluginsModule)),
            _ => (_authorization, typeof(IAuthorizationModule))
        };

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{database.Module.Name}"] = database.ConnectionString,
            ["Messaging:Retry:BaseDelay"] = "00:00:00.010",
            ["Messaging:Retry:MaxDelay"] = "00:00:00.200",
            ["Modules:Groups:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        }).Build();

        var graphBuilder = AuthorizationCompositionRoot.GetBuilder();
        // authorization is the last one, it builds the graph
        foreach (var root in new IModuleCompositionRoot[] { _identity, _groups, _plugins, _authorization })
            root.Initialize(configuration, EventBus, graphBuilder);
    }

    public SqlDatabase Database { get; }
    public IModuleCompositionRoot Root { get; }
    public InMemoryEventBus EventBus { get; } = new();

    public static async Task<SqlModule> CreateAsync(LocalDbInstance server, ModuleSchema module)
    {
        return new SqlModule(await server.CreateDatabaseAsync(module));
    }

    public async Task StartWorkersAsync()
    {
        using (var scope = Root.CreateScope())
            _workers = scope.ServiceProvider.GetServices<IHostedService>().ToList();
        foreach (var worker in _workers)
            await worker.StartAsync(TestContext.Current.CancellationToken);
    }

    // every call has its own scope, like a call of the api
    public async Task ExecuteAsync<TCommand>(TCommand command) where TCommand : ICommand
    {
        await using var scope = Root.CreateAsyncScope();
        await ModuleOf(scope).ExecuteCommandAsync(command);
    }

    public async Task<TResult> QueryAsync<TQuery, TResult>(TQuery query) where TQuery : IQuery<TResult>
    {
        await using var scope = Root.CreateAsyncScope();
        return await ModuleOf(scope).ExecuteQueryAsync<TQuery, TResult>(query);
    }

    // a change with the services of the module and one save, like a command
    public async Task SaveAsync(Func<IServiceProvider, Task> change)
    {
        await using var scope = Root.CreateAsyncScope();
        await change(scope.ServiceProvider);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
    }

    public Task AddAsync(params object[] entities) => SaveAsync(async services =>
        await services.GetRequiredService<DbContext>().AddRangeAsync(entities, TestContext.Current.CancellationToken));

    public async Task<TResult> ReadAsync<TResult>(Func<IServiceProvider, Task<TResult>> read)
    {
        await using var scope = Root.CreateAsyncScope();
        return await read(scope.ServiceProvider);
    }

    // two requests at once: both read and change before either saves. The first save has to succeed, the result is the error of
    // the second one, null when it was saved too
    public async Task<Exception?> RaceAsync(Func<IServiceProvider, Task> first, Func<IServiceProvider, Task> second)
    {
        await using var firstScope = Root.CreateAsyncScope();
        await using var secondScope = Root.CreateAsyncScope();
        await first(firstScope.ServiceProvider);
        await second(secondScope.ServiceProvider);

        await firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        return await Record.ExceptionAsync(() => secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync());
    }

    // the api answers with a conflict only when it knows which index refused the save
    public async Task AssertSecondIsRefusedAsync(string index, Func<IServiceProvider, Task> first, Func<IServiceProvider, Task> second)
    {
        var refused = Assert.IsType<UniqueConstraintViolationException>(await RaceAsync(first, second));
        Assert.Equal(index, refused.IndexName);
    }

    public Task WaitForEmptyQueuesAsync() => Root.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in _workers.Reverse())
            await worker.StopAsync(CancellationToken.None);

        await _authorization.DisposeAsync();
        await _plugins.DisposeAsync();
        await _groups.DisposeAsync();
        await _identity.DisposeAsync();
        await Database.DisposeAsync();
    }

    // the module of the test finds the SQL Server in the configuration
    private Action<DbContextOptionsBuilder>? MemoryUnlessTested(string module) => Database.Module.Name == module ? null : InMemoryDatabase.Create();

    private IModule ModuleOf(AsyncServiceScope scope) => (IModule)scope.ServiceProvider.GetRequiredService(_moduleInterface);

    private sealed class NoConnections : IClientConnections
    {
        public bool IsConnected(Guid clientId) => false;
    }
}
