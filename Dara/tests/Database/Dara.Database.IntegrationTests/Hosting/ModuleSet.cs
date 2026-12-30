using System.Security.Cryptography;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.Modules.Authorization.Infrastructure;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Infrastructure;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Infrastructure;
using Dara.Modules.Plugins.Infrastructure;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dara.Database.IntegrationTests.Hosting;

// the four modules put together like in the api; a module without its own database of SQL Server stays in memory. The workers
// run only when a test starts them
public sealed class ModuleSet : IAsyncDisposable
{
    private readonly List<IHostedService> _workers = [];

    // connectionStrings: by the name of the module
    public ModuleSet(IReadOnlyDictionary<string, string> connectionStrings)
    {
        Identity = new IdentityCompositionRoot(new IdentityOptions { PasswordHashIterations = 1000 }) { Database = MemoryUnlessGiven("Identity") };
        Groups = new GroupsCompositionRoot(new NoConnections()) { Database = MemoryUnlessGiven("Groups") };
        Plugins = new PluginsCompositionRoot { Database = MemoryUnlessGiven("Plugins") };
        Authorization = new AuthorizationCompositionRoot { Database = MemoryUnlessGiven("Authorization") };

        var settings = connectionStrings.ToDictionary(c => $"ConnectionStrings:{c.Key}", string? (c) => c.Value);
        settings["Messaging:Retry:BaseDelay"] = "00:00:00.010";
        settings["Messaging:Retry:MaxDelay"] = "00:00:00.200";
        settings["Modules:Groups:ApiKeyProtection:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var graphBuilder = AuthorizationCompositionRoot.GetBuilder();
        // authorization is the last one, it builds the graph
        foreach (var root in All)
            root.Initialize(configuration, EventBus, graphBuilder);

        // the module finds the SQL Server in the configuration
        Action<DbContextOptionsBuilder>? MemoryUnlessGiven(string module) => connectionStrings.ContainsKey(module) ? null : InMemoryDatabase.Create();
    }

    public IModuleCompositionRoot Identity { get; }
    public IModuleCompositionRoot Groups { get; }
    public IModuleCompositionRoot Plugins { get; }
    public IModuleCompositionRoot Authorization { get; }
    public IReadOnlyList<IModuleCompositionRoot> All => [Identity, Groups, Plugins, Authorization];
    public InMemoryEventBus EventBus { get; } = new();

    public async Task StartWorkersAsync(params IReadOnlyList<IModuleCompositionRoot> roots)
    {
        foreach (var root in roots)
        {
            await using var scope = root.CreateAsyncScope();
            foreach (var worker in scope.ServiceProvider.GetServices<IHostedService>())
            {
                await worker.StartAsync(TestContext.Current.CancellationToken);
                _workers.Add(worker);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var worker in Enumerable.Reverse(_workers))
            await worker.StopAsync(CancellationToken.None);

        foreach (var root in All.Reverse())
            await root.DisposeAsync();
    }

    private sealed class NoConnections : IClientConnections
    {
        public bool IsConnected(Guid clientId) => false;
    }
}
