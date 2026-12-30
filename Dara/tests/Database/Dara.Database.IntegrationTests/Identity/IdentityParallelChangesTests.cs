using Dara.BuildingBlocks.Application.Exceptions;
using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Identity.Application.UserSessions.Authentication;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Domain.UserSessions;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Identity;

// what works once also works once for two requests at the same time
public class IdentityParallelChangesTests(LocalDbInstance server)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private static readonly DateTime Later = IdentityData.Now.AddMinutes(1);

    // two valid tokens from one would hide a stolen copy
    [Fact]
    public async Task RefreshTokenGivesOneNewToken()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var clientId = await AddSessionAsync(module, "old");

        var refused = await module.RaceAsync(
            services => RefreshAsync(services, clientId, "old", "first", Later),
            services => RefreshAsync(services, clientId, "old", "second", Later));

        Assert.IsType<ConcurrencyConflictException>(refused);
        Assert.Equal(["first"], await ReadActiveTokensAsync(module, clientId));
    }

    // the grace of a used token gives one more token, not one to each of two requests
    [Fact]
    public async Task RepeatedRefreshTokenGivesOneNewToken()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var clientId = await AddSessionAsync(module, "old");
        await module.SaveAsync(services => RefreshAsync(services, clientId, "old", "lost", Later.AddSeconds(-1)));

        var refused = await module.RaceAsync(
            services => RefreshAsync(services, clientId, "old", "first", Later),
            services => RefreshAsync(services, clientId, "old", "second", Later));

        Assert.IsType<ConcurrencyConflictException>(refused);
        Assert.Equal(["first"], await ReadActiveTokensAsync(module, clientId));
    }

    [Fact]
    public async Task LoginCodeSignsInOnce()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var phone = NewPhone();
        phone.IssueLoginCode("code", IdentityData.Now, CodeLifetime);
        await module.AddAsync(phone);

        Assert.IsType<ConcurrencyConflictException>(await module.RaceAsync(UseCodeAsync, UseCodeAsync));

        async Task UseCodeAsync(IServiceProvider services)
        {
            var client = await services.GetRequiredService<IClientRepository>().FindByLoginCodeHashAsync("code");
            Assert.True(client!.ConsumeLoginCode("code", Later));
        }
    }

    [Fact]
    public async Task RegistrationCodeRegistersOneClient()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        await module.SaveAsync(async services =>
        {
            var user = IdentityData.NewUser(services, "alice");
            user.CreateClientRegistrationCode("code", IdentityData.Now, CodeLifetime);
            await services.GetRequiredService<IUserRepository>().AddAsync(user);
        });
        var clientsBefore = await CountClientsAsync();

        Assert.IsType<ConcurrencyConflictException>(await module.RaceAsync(RegisterAsync, RegisterAsync));

        Assert.Equal(clientsBefore + 1, await CountClientsAsync());

        async Task RegisterAsync(IServiceProvider services)
        {
            var user = await services.GetRequiredService<IUserRepository>().FindByClientRegistrationCodeHashAsync("code");
            Assert.True(user!.UseClientRegistrationCode("code", Later));
            await services.GetRequiredService<IClientRepository>().AddAsync(
                Client.Register(user.Id, ClientKind.PluginHost, ClientDeviceType.Phone, null, 0, Later));
        }

        async Task<int> CountClientsAsync() => int.Parse((await module.Database.ReadAsync("SELECT COUNT(*) FROM Clients"))[0][0]);
    }

    // a change of the password ends the other sign-ins, one with the old password at that moment would stay
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OldPasswordDoesNotSignInDuringItsChange(bool signInFirst)
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        await module.SaveAsync(async services =>
            await services.GetRequiredService<IUserRepository>().AddAsync(IdentityData.NewUser(services, "alice")));

        var refused = signInFirst ? await module.RaceAsync(SignInAsync, ChangeAsync) : await module.RaceAsync(ChangeAsync, SignInAsync);

        Assert.IsType<ConcurrencyConflictException>(refused);

        async Task SignInAsync(IServiceProvider services) =>
            Assert.NotNull(await services.GetRequiredService<CredentialsVerifier>().VerifyAsync("alice", IdentityData.Password, Later));

        async Task ChangeAsync(IServiceProvider services)
        {
            var user = await services.GetRequiredService<IUserRepository>().FindByLoginAsync("alice");
            user!.ChangePassword(IdentityData.Password, "another horse battery", services.GetRequiredService<IPasswordHasher>());
        }
    }

    [Fact]
    public async Task RevokedClientStaysRevokedWhenItIsRenamedMeanwhile()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var phone = NewPhone();
        await module.AddAsync(phone);

        var refused = await module.RaceAsync(
            async services => (await FindClientAsync(services)).Revoke(Later),
            async services => (await FindClientAsync(services)).Rename("Kitchen"));

        Assert.IsType<ConcurrencyConflictException>(refused);
        var client = await module.ReadAsync(FindClientAsync);
        Assert.Equal((Later, phone.Name), (client.RevokedAt, client.Name));

        async Task<Client> FindClientAsync(IServiceProvider services) =>
            (await services.GetRequiredService<IClientRepository>().FindByIdAsync(phone.Id))!;
    }

    private static async Task<ClientId> AddSessionAsync(SqlModule module, string token)
    {
        var clientId = new ClientId(Guid.NewGuid());
        await module.AddAsync(UserSession.StartWithTokens(clientId, new UserId(Guid.NewGuid()), token, IdentityData.Now, Lifetime));
        return clientId;
    }

    private static async Task RefreshAsync(IServiceProvider services, ClientId clientId, string token, string newToken, DateTime now)
    {
        var session = await FindSessionAsync(services, clientId);
        Assert.Equal(RefreshOutcome.Refreshed, session.Refresh(token, newToken, now, Lifetime, Grace));
    }

    private static async Task<IEnumerable<string>> ReadActiveTokensAsync(SqlModule module, ClientId clientId)
    {
        var session = await module.ReadAsync(services => FindSessionAsync(services, clientId));
        return session.Tokens.Where(t => t.IsActive(Later)).Select(t => t.TokenHash);
    }

    private static async Task<UserSession> FindSessionAsync(IServiceProvider services, ClientId clientId) =>
        (await services.GetRequiredService<IUserSessionRepository>().FindByClientIdAsync(clientId))!;

    private static Client NewPhone() =>
        Client.Register(new UserId(Guid.NewGuid()), ClientKind.PluginHost, ClientDeviceType.Phone, null, 0, IdentityData.Now);
}
