using System.Security.Cryptography;
using System.Text;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Ports;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Dara.Modules.Identity.Infrastructure.Users.Passwords;
using Dara.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Identity.IntegrationTests;

// what a copy of the database gives away: a short code only with the key of the server and only while it is open, a password
// only at the price of the current number of iterations
public class StoredSecretsTests
{
    private static readonly string Key = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());

    // a plain hash of eight characters is guessed at once
    [Fact]
    public async Task StoredCodeCannotBeCheckedWithoutTheKeyOfTheServer()
    {
        await using var host = IdentityModuleHost.Create(clientCodesKey: Key);
        var alice = await host.RegisterAsync("alice");

        var code = (await host.CreateRegistrationCodeAsync(alice)).Code!;

        var stored = Assert.Single(await ReadCodesAsync(host));
        var bytes = System.Buffers.Text.Base64Url.DecodeFromChars(stored);
        Assert.NotEqual(SHA256.HashData(Encoding.UTF8.GetBytes(code)), bytes);
        Assert.Equal(HMACSHA256.HashData(Convert.FromBase64String(Key), Encoding.UTF8.GetBytes(code)), bytes);
    }

    // with a key in the settings the codes stay good after a restart, without one every start has its own
    [Fact]
    public async Task CodeIsKnownOnlyToServersWithTheSameKey()
    {
        await using var server = IdentityModuleHost.Create(clientCodesKey: Key);
        await using var restarted = IdentityModuleHost.Create(clientCodesKey: Key);
        await using var withoutKey = IdentityModuleHost.Create();
        await using var alsoWithoutKey = IdentityModuleHost.Create();

        var hash = Hash(server, "ABCDEFGH");

        Assert.Equal(hash, Hash(restarted, "abcd-efgh"));
        Assert.NotEqual(hash, Hash(withoutKey, "ABCDEFGH"));
        Assert.NotEqual(Hash(withoutKey, "ABCDEFGH"), Hash(alsoWithoutKey, "ABCDEFGH"));
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("AAECAwQFBgcICQoLDA0ODw==")]
    public void WrongKeyStopsTheStart(string key)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => IdentityModuleHost.Create(clientCodesKey: key));

        Assert.Contains("Modules:Identity:ClientCodes:Key", refused.Message);
        Assert.DoesNotContain(key, refused.Message);
    }

    // at the start the ones that expired while the server was off
    [Fact]
    public async Task ExpiredCodesAreRemovedAtTheStartAndThenEveryTenMinutes()
    {
        await using var host = IdentityModuleHost.Create();
        var alice = await host.RegisterAsync("alice");
        var phone = await host.RegisterClientAsync(alice, "phone");
        var computer = await host.RegisterClientAsync(alice, "pc");
        await host.CreateRegistrationCodeAsync(alice);
        await host.IssueLoginCodeAsync(alice, phone.ClientId);
        host.Clock.Advance(TimeSpan.FromMinutes(10));

        await host.StartWorkersAsync(TestContext.Current.CancellationToken);
        await Eventually.WaitUntilAsync(async () => (await ReadCodesAsync(host)).Count == 0, "the removal of the codes that expired before the start");

        await host.CreateRegistrationCodeAsync(alice);
        await host.IssueLoginCodeAsync(alice, phone.ClientId);
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        var openRegistration = await host.CreateRegistrationCodeAsync(alice);
        var openLogin = await host.IssueLoginCodeAsync(alice, computer.ClientId);
        host.Clock.Advance(TimeSpan.FromMinutes(5));

        await Eventually.WaitUntilAsync(async () => (await ReadCodesAsync(host)).Count == 2, "the removal of the two expired codes");
        Assert.True((await host.RegisterClientWithCodeAsync(openRegistration.Code!)).Succeeded);
        Assert.True((await host.SignInWithCodeAsync(openLogin.Code!)).Succeeded);
    }

    // the number of iterations grew since the account was made
    [Fact]
    public async Task WeakerPasswordHashIsReplacedAtTheNextSignIn()
    {
        await using var host = IdentityModuleHost.Create();
        await host.RegisterAsync("alice");
        var weak = new AspNetPasswordHasher(new IdentityOptions { PasswordHashIterations = 100 }).Hash(IdentityModuleHost.Password);
        await SetPasswordHashAsync(host, weak);

        Assert.False((await host.SignInAccountAsync("alice", "wrong-password")).Succeeded);
        Assert.Equal(weak, await ReadPasswordHashAsync(host));

        Assert.True((await host.SignInAccountAsync("alice")).Succeeded);
        var replaced = await ReadPasswordHashAsync(host);
        Assert.NotEqual(weak, replaced);

        Assert.True((await host.SignInAccountAsync("alice")).Succeeded);
        Assert.Equal(replaced, await ReadPasswordHashAsync(host));
    }

    // owasp for pbkdf2 with hmac-sha512; a hash with fewer would ask for a new one
    [Fact]
    public void PasswordCostsTheRecommendedNumberOfIterations()
    {
        var hash = new AspNetPasswordHasher(new IdentityOptions()).Hash(IdentityModuleHost.Password);

        var recommended = new AspNetPasswordHasher(new IdentityOptions { PasswordHashIterations = 220_000 });
        Assert.Equal(PasswordCheck.Success, recommended.Verify(hash, IdentityModuleHost.Password));
    }

    private static string Hash(IdentityModuleHost host, string code)
    {
        using var scope = host.Root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IClientCodeFactory>().Hash(code);
    }

    private static async Task<List<string>> ReadCodesAsync(IdentityModuleHost host)
    {
        var registration = await host.ReadAsync(r => r.Query<User>().ToList().SelectMany(u => u.ClientRegistrationCodes).Select(c => c.Hash).ToList());
        var login = await host.ReadAsync(r => r.Query<Client>().ToList().Where(c => c.LoginCode != null).Select(c => c.LoginCode!.Hash).ToList());
        return [.. registration, .. login];
    }

    private static Task<string> ReadPasswordHashAsync(IdentityModuleHost host) => host.ReadAsync(r => r.Query<User>().Single().PasswordHash);

    private static async Task SetPasswordHashAsync(IdentityModuleHost host, string hash)
    {
        await using var scope = host.Root.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        context.Entry(await context.Set<User>().SingleAsync()).Property(u => u.PasswordHash).CurrentValue = hash;
        await context.SaveChangesAsync();
    }
}
