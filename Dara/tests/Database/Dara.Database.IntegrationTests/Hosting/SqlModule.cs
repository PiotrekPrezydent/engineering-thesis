using Dara.BuildingBlocks.Application;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Authorization.Application;
using Dara.Modules.Groups.Application;
using Dara.Modules.Identity.Application;
using Dara.Modules.Plugins.Application;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Hosting;

// one module on a database of SQL Server; the others stay in memory and only define their part of the relation graph. The workers
// run only when a test starts them
public sealed class SqlModule : IAsyncDisposable
{
    private readonly ModuleSet _modules;
    private readonly Type _moduleInterface;

    private SqlModule(SqlDatabase database)
    {
        Database = database;
        _modules = new ModuleSet(new Dictionary<string, string> { [database.Module.Name] = database.ConnectionString });
        (Root, _moduleInterface) = database.Module.Name switch
        {
            "Identity" => (_modules.Identity, typeof(IIdentityModule)),
            "Groups" => (_modules.Groups, typeof(IGroupsModule)),
            "Plugins" => (_modules.Plugins, typeof(IPluginsModule)),
            _ => (_modules.Authorization, typeof(IAuthorizationModule))
        };
    }

    public SqlDatabase Database { get; }
    public IModuleCompositionRoot Root { get; }
    public InMemoryEventBus EventBus => _modules.EventBus;

    public static async Task<SqlModule> CreateAsync(LocalDbInstance server, ModuleSchema module)
    {
        return new SqlModule(await server.CreateDatabaseAsync(module));
    }

    public Task StartWorkersAsync() => _modules.StartWorkersAsync(Root);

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
        await _modules.DisposeAsync();
        await Database.DisposeAsync();
    }

    private IModule ModuleOf(AsyncServiceScope scope) => (IModule)scope.ServiceProvider.GetRequiredService(_moduleInterface);
}
