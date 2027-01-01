using System.Security.Cryptography;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.Database.IntegrationTests.Identity;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.MigrationService.Seeding;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Identity.Infrastructure.Users.Passwords;
using Dara.Modules.Plugins.Application.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Dara.Database.IntegrationTests.Seeding;

// every update of the program runs this seed on the database of a server in use: it must not undo what its people changed
public class DefaultSeedTests(LocalDbInstance server)
{
    private const string OwnUrl = "http://nas.test:5290/dara-plugins";

    private readonly AesGcmSecretProtector _protector = NewProtector();

    [Fact]
    public async Task ServerMovedInThePanelKeepsItsAddressAndItsKey()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Plugins);
        await SaveAsync(database, OwnUrl, "own key");

        Assert.Equal("unchanged", await UpdateAsync(database, url: null, "key of the settings"));

        Assert.Equal((OwnUrl, WithKey("own key")), await ReadAsync(database));
    }

    [Fact]
    public async Task ServerAtTheDefaultAddressFollowsTheKeyOfTheSettings()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Plugins);
        Assert.Equal("missing", await UpdateAsync(database, url: null, "first"));
        await SaveAsync(database, DefaultSeed.LocalStorageUrl, "first");

        Assert.Equal("unchanged", await UpdateAsync(database, url: null, "first"));
        Assert.Equal("updated", await UpdateAsync(database, url: null, "second"));

        Assert.Equal((DefaultSeed.LocalStorageUrl, WithKey("second")), await ReadAsync(database));
    }

    [Fact]
    public async Task AddressOfTheSettingsWinsWithItsKey()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Plugins);
        await SaveAsync(database, OwnUrl, "own key");

        Assert.Equal("updated", await UpdateAsync(database, "http://files.test/plugins/", "new key"));
        Assert.Equal("unchanged", await UpdateAsync(database, "http://files.test/plugins/", "new key"));

        Assert.Equal(("http://files.test/plugins", WithKey("new key")), await ReadAsync(database));
    }

    [Fact]
    public async Task CredentialsNobodyCanReadAreReplaced()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Plugins);
        await SaveAsync(database, DefaultSeed.LocalStorageUrl, "lost", NewProtector());

        Assert.Equal("updated", await UpdateAsync(database, url: null, "new key"));

        Assert.Equal((DefaultSeed.LocalStorageUrl, WithKey("new key")), await ReadAsync(database));
    }

    [Fact]
    public async Task DatabaseHasAccountsOnlyWithTablesAndAnAccount()
    {
        await using var withoutTables = await server.CreateEmptyDatabaseAsync(ModuleSchema.Identity);
        Assert.False(await HasAccountsAsync(withoutTables));

        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Identity);
        Assert.False(await HasAccountsAsync(database));

        await using (var context = database.NewContext())
        {
            context.Add(User.Register("alice", "alice@example.com", IdentityData.Password, IdentityData.Now,
                new AspNetPasswordHasher(new IdentityOptions()), NoUsersYet.Instance));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.True(await HasAccountsAsync(database));
    }

    [Fact]
    public void AccountSettingsAreNeededOnlyWithoutAccounts()
    {
        var onlyTheKey = Settings(("Storage:ApiKeys:0", "key"));

        var settings = DefaultSeedSettings.Read(onlyTheKey, hasAccounts: true, out var problems);
        Assert.Empty(problems);
        Assert.Null(settings!.StorageUrl);

        Assert.Null(DefaultSeedSettings.Read(onlyTheKey, hasAccounts: false, out problems));
        Assert.Equal(["No ServerAdminLogin", "No ServerAdminEmail", "No ServerAdminPassword"], problems);

        var shortPassword = Settings(("Storage:ApiKeys:0", "key"), ("ServerAdminLogin", "admin"), ("ServerAdminEmail", "admin@example.com"), ("ServerAdminPassword", "1234567"));
        Assert.Null(DefaultSeedSettings.Read(shortPassword, hasAccounts: false, out problems));
        Assert.Equal("ServerAdminPassword needs 8 to 128 characters", Assert.Single(problems));
    }

    private async Task SaveAsync(SqlDatabase database, string url, string key, AesGcmSecretProtector? protector = null)
    {
        var (id, owner) = (new FileStorageServerId(Guid.NewGuid()), new Dara.Modules.Plugins.Domain.Common.UserId(Guid.NewGuid()));
        await using var context = database.NewContext();
        context.Add(FileStorageServer.CreateDefault(id, owner, "Files", "dara-storage", url, (protector ?? _protector).ProtectAuthConfig(owner, id, WithKey(key))));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> UpdateAsync(SqlDatabase database, string? url, string key)
    {
        await using var context = (PluginsContext)database.NewContext();
        return await DefaultSeed.UpdateStorageServerAsync(context, new DefaultSeedSettings(null, url, WithKey(key)), _protector, TestContext.Current.CancellationToken);
    }

    private async Task<(string Url, string? AuthConfig)> ReadAsync(SqlDatabase database)
    {
        await using var context = (PluginsContext)database.NewContext();
        var saved = await context.FileStorageServers.SingleAsync(TestContext.Current.CancellationToken);
        return (saved.Url, _protector.UnprotectAuthConfig(saved));
    }

    private static async Task<bool> HasAccountsAsync(SqlDatabase database)
    {
        await using var context = (IdentityContext)database.NewContext();
        return await DefaultSeed.HasAccountsAsync(context, TestContext.Current.CancellationToken);
    }

    private static string WithKey(string key) => $$"""{"apiKey":"{{key}}"}""";

    private static IConfiguration Settings(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value)).Build();

    private static AesGcmSecretProtector NewProtector() =>
        new(new SecretKeyRing(new SecretProtectionOptions { Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) }));
}
