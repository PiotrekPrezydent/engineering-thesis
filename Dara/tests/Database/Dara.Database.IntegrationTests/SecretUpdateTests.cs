using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.Database.IntegrationTests.Plugins;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.MigrationService.Secrets;
using Dara.Modules.Groups.Application.AgentOwners;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Dara.Modules.Plugins.Application.FileStorageServers;
using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Database.IntegrationTests;

// after the migration the server needs only its current key; a secret nobody can read must not stop the others
public class SecretUpdateTests(LocalDbInstance server)
{
    private static readonly byte[] OldKey = RandomNumberGenerator.GetBytes(32);
    private static readonly byte[] NewKey = RandomNumberGenerator.GetBytes(32);

    private readonly AesGcmSecretProtector _before = new(Keys(OldKey, 1));
    private readonly AesGcmSecretProtector _withoutOldKey = new(Keys(NewKey, 2));

    [Fact]
    public async Task EveryReadableApiKeyGetsTheCurrentKey()
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Groups);
        var bob = new UserId(Guid.NewGuid());
        await using (var context = (GroupsContext)database.NewContext())
        {
            var owner = AgentOwner.Create(bob);
            AddKey(owner, "old", id => _before.ProtectApiKey(bob, id, "old-secret"));
            AddKey(owner, "first format", _ => new EncryptedApiKey(FirstFormat("first-secret")));
            AddKey(owner, "of another server", id => new AesGcmSecretProtector(Keys(RandomNumberGenerator.GetBytes(32), 1)).ProtectApiKey(bob, id, "lost"));
            context.Add(owner);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(2, await UpdateAsync());
        Assert.Equal(0, await UpdateAsync());

        await using (var context = (GroupsContext)database.NewContext())
        {
            var keys = (await context.AgentOwners.Include(o => o.ApiKeys).SingleAsync(TestContext.Current.CancellationToken)).ApiKeys.ToDictionary(k => k.Name);
            Assert.Equal("old-secret", _withoutOldKey.UnprotectApiKey(bob, keys["old"].Id, keys["old"].EncryptedKey));
            Assert.Equal("first-secret", _withoutOldKey.UnprotectApiKey(bob, keys["first format"].Id, keys["first format"].EncryptedKey));
        }

        async Task<int> UpdateAsync()
        {
            await using var context = (GroupsContext)database.NewContext();
            return await NewUpdate().UpdateApiKeysAsync(context, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task EveryReadableStorageCredentialGetsTheCurrentKey()
    {
        const string credentials = """{"token":"storage-secret"}""";
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Plugins);
        var plain = PluginsData.Server("Plain", new EncryptedAuthConfig(credentials));
        var old = PluginsData.Server("Old");
        old.RenewAuthConfig(_before.ProtectAuthConfig(old.OwnerId, old.Id, credentials));
        var unreadable = PluginsData.Server("Of another server");
        unreadable.RenewAuthConfig(new AesGcmSecretProtector(Keys(RandomNumberGenerator.GetBytes(32), 1))
            .ProtectAuthConfig(unreadable.OwnerId, unreadable.Id, credentials));
        await using (var context = (PluginsContext)database.NewContext())
        {
            context.AddRange(unreadable, plain, old, PluginsData.Server("Without"));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(2, await UpdateAsync());
        Assert.Equal(0, await UpdateAsync());

        await using (var context = (PluginsContext)database.NewContext())
        {
            var servers = await context.FileStorageServers.ToDictionaryAsync(s => s.Name, TestContext.Current.CancellationToken);
            Assert.Equal(credentials, _withoutOldKey.UnprotectAuthConfig(servers["Plain"]));
            Assert.Equal(credentials, _withoutOldKey.UnprotectAuthConfig(servers["Old"]));
            Assert.Null(servers["Without"].EncryptedAuthConfig);
        }

        async Task<int> UpdateAsync()
        {
            await using var context = (PluginsContext)database.NewContext();
            return await NewUpdate().UpdateStorageServersAsync(context, TestContext.Current.CancellationToken);
        }
    }

    private static SecretUpdate NewUpdate()
    {
        var keys = Keys(NewKey, 2, OldKey);
        return new SecretUpdate(keys, new AesGcmSecretProtector(keys), NullLogger.Instance);
    }

    private static void AddKey(AgentOwner owner, string name, Func<ApiKeyId, EncryptedApiKey> encrypt)
    {
        var id = new ApiKeyId(Guid.NewGuid());
        owner.AddApiKey(id, name, "google", encrypt(id));
    }

    // base64 of the key version, the nonce, the tag and the cipher text, as the first version of the server wrote it
    private static string FirstFormat(string apiKey)
    {
        var version = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(version, 1);
        var nonce = RandomNumberGenerator.GetBytes(12);
        var tag = new byte[16];
        var plain = Encoding.UTF8.GetBytes(apiKey);
        var cipher = new byte[plain.Length];
        using var aes = new AesGcm(OldKey, tag.Length);
        aes.Encrypt(nonce, plain, cipher, tag, version);
        return Convert.ToBase64String([.. version, .. nonce, .. tag, .. cipher]);
    }

    private static SecretKeyRing Keys(byte[] current, int version, byte[]? previous = null) => new(new SecretProtectionOptions
    {
        Key = Convert.ToBase64String(current),
        KeyVersion = version,
        PreviousKeys = previous is null ? new Dictionary<int, string>() : new Dictionary<int, string> { [1] = Convert.ToBase64String(previous) }
    });
}
