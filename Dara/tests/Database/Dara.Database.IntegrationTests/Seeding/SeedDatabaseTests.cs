using System.Security.Cryptography;
using Dara.BuildingBlocks.Application;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.Database.IntegrationTests.Hosting;
using Dara.MigrationService.Persistence;
using Dara.MigrationService.Seeding;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Identity.Application;
using Dara.Modules.Identity.Application.Clients.Commands.RegisterClient;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.Users.Commands.CreateClientRegistrationCode;
using Dara.Modules.Identity.Application.Users.Commands.RegisterUser;
using Dara.Modules.Identity.Application.UserSessions.Commands.SignOutClient;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Seeding;

// the seed writes by itself what the modules make from their events, so a change of a module that the seed does not follow
// would give a developer data the product never makes
public class SeedDatabaseTests
{
    private const string Password = "Seed-Test-2026";
    private const string StorageUrl = "https://files.example";
    private const string Prompt = "Answer in one sentence.";

    [Fact]
    public async Task SeedLeavesTheSameDataAsTheCommands()
    {
        var expected = await RunCommandsAsync();
        var seeded = await RunSeedAsync();

        Assert.NotEmpty(expected);
        var missing = expected.Except(seeded).Select(line => $"only the commands: {line}");
        var extra = seeded.Except(expected).Select(line => $"only the seed: {line}");
        Assert.True(expected.SequenceEqual(seeded), string.Join(Environment.NewLine, [$"{expected.Count} rows, {seeded.Count} from the seed", .. missing, .. extra]));
    }

    private static async Task<IReadOnlyList<string>> RunCommandsAsync()
    {
        await using var modules = new ModuleSet(new Dictionary<string, string>());
        await modules.StartWorkersAsync(modules.All);

        var alice = await ExecuteAsync<IIdentityModule, RegisterUserCommand, Guid>(modules.Identity, new("alice", "alice@dara.local", Password));
        var bob = await ExecuteAsync<IIdentityModule, RegisterUserCommand, Guid>(modules.Identity, new("bob", "bob@dara.local", Password));
        var code = await ExecuteAsync<IIdentityModule, CreateClientRegistrationCodeCommand, ClientCode>(modules.Identity, new(alice));
        var computer = await ExecuteAsync<IIdentityModule, RegisterClientCommand, ClientTokensResult>(modules.Identity,
            new(code.Code, nameof(ClientKind.PluginHost), nameof(ClientDeviceType.Pc), null));
        // the seed gives nobody the first token of a client
        await ExecuteAsync<IIdentityModule, SignOutClientCommand>(modules.Identity, new(alice, computer.ClientId));
        await EmptyQueues.WaitUntilProcessedAsync(modules.All, TestContext.Current.CancellationToken);

        await AddDefaultStorageServerAsync(modules.Plugins, alice);
        var key = await ExecuteAsync<IGroupsModule, AddApiKeyCommand, Guid>(modules.Groups, new(alice, "Gemini", "google", "secret"));
        var agent = await ExecuteAsync<IGroupsModule, AddAgentConfigurationCommand, Guid>(modules.Groups,
            new(alice, "Home", "google", "gemini-3.5-flash-lite", key, null, Prompt));
        var owner = await MainClientOfAsync(modules, alice);
        var group = await ExecuteAsync<IGroupsModule, CreateGroupCommand, CreateGroupResult>(modules.Groups, new(owner, "Dom"));
        await ExecuteAsync<IGroupsModule, ChooseGroupAgentCommand>(modules.Groups, new(group.GroupId, owner, agent));
        await ExecuteAsync<IGroupsModule, JoinGroupCommand>(modules.Groups, new(group.GroupId, await MainClientOfAsync(modules, bob), group.JoinCode));
        await ExecuteAsync<IGroupsModule, JoinGroupCommand>(modules.Groups, new(group.GroupId, computer.ClientId, group.JoinCode));
        await EmptyQueues.WaitUntilProcessedAsync(modules.All, TestContext.Current.CancellationToken);

        var scopes = modules.All.Select(m => m.CreateAsyncScope()).ToList();
        var content = await DatabaseContent.ReadAsync([.. scopes.Select(s => s.ServiceProvider.GetRequiredService<DbContext>())], TestContext.Current.CancellationToken);
        foreach (var scope in scopes)
            await scope.DisposeAsync();
        return content;
    }

    private static async Task<IReadOnlyList<string>> RunSeedAsync()
    {
        var databases = new Dictionary<string, Action<DbContextOptionsBuilder>>();
        await using (var contexts = new ModuleContexts(OptionsOf))
        {
            var seed = new SeedDatabase(contexts, SeedRelationGraph.Build(), new AesGcmSecretProtector(NewKeys()), DateTime.UtcNow);
            var alice = seed.SeedUser("alice", "alice@dara.local", Password);
            var bob = seed.SeedUser("bob", "bob@dara.local", Password);
            var computer = seed.SeedClient(alice, ClientKind.PluginHost, ClientDeviceType.Pc);
            seed.SeedDefaultStorageServer(alice, "Files", "dara-storage", StorageUrl, authConfig: null);
            var key = seed.SeedApiKey(alice, "Gemini", "google", "secret");
            var agent = seed.SeedAgentConfiguration(alice, "Home", "google", "gemini-3.5-flash-lite", key, systemPrompt: Prompt);
            var group = seed.SeedGroup(seed.MainClientOf(alice), "Dom", agent);
            seed.SeedGroupMember(group, seed.MainClientOf(bob));
            seed.SeedGroupMember(group, computer);
            await seed.SaveAsync(TestContext.Current.CancellationToken);
        }

        await using var saved = new ModuleContexts(OptionsOf);
        return await DatabaseContent.ReadAsync(saved.All, TestContext.Current.CancellationToken);

        DbContextOptions OptionsOf(string module)
        {
            if (!databases.TryGetValue(module, out var database))
                databases.Add(module, database = InMemoryDatabase.Create());
            var options = new DbContextOptionsBuilder();
            database(options);
            return options.Options;
        }
    }

    // no command creates the default server, but its event has to give what the event of every server gives
    private static async Task AddDefaultStorageServerAsync(IModuleCompositionRoot plugins, Guid ownerId)
    {
        await using var scope = plugins.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IFileStorageServerRepository>().AddAsync(
            FileStorageServer.CreateDefault(new FileStorageServerId(Guid.NewGuid()), new UserId(ownerId), "Files", "dara-storage", StorageUrl, authConfig: null));
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
    }

    private static SecretKeyRing NewKeys() => new(new SecretProtectionOptions { Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) });

    private static async Task<Guid> MainClientOfAsync(ModuleSet modules, Guid userId)
    {
        await using var scope = modules.Identity.CreateAsyncScope();
        var clients = await scope.ServiceProvider.GetRequiredService<DbContext>().Set<Client>().ToListAsync(TestContext.Current.CancellationToken);
        return clients.Single(c => c.IsMain && c.UserId.Value == userId).Id.Value;
    }

    private static async Task<TResult> ExecuteAsync<TModule, TCommand, TResult>(IModuleCompositionRoot root, TCommand command)
        where TModule : IModule where TCommand : ICommand<TResult>
    {
        await using var scope = root.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TModule>().ExecuteCommandAsync<TCommand, TResult>(command);
    }

    private static async Task ExecuteAsync<TModule, TCommand>(IModuleCompositionRoot root, TCommand command)
        where TModule : IModule where TCommand : ICommand
    {
        await using var scope = root.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TModule>().ExecuteCommandAsync(command);
    }
}
