using Dara.BuildingBlocks.Application.Exceptions;
using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.UserSessions;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Identity;

// what works once also works once for two requests at the same time
public class IdentityParallelChangesTests(LocalDbInstance server)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private static readonly DateTime Later = IdentityData.Now.AddMinutes(1);

    // two valid tokens from one would hide a stolen copy
    [Fact]
    public async Task RefreshTokenGivesOneNewToken()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var clientId = new ClientId(Guid.NewGuid());
        await module.AddAsync(UserSession.StartWithTokens(clientId, new UserId(Guid.NewGuid()), "old", IdentityData.Now, Lifetime));

        var refused = await module.RaceAsync(services => RefreshAsync(services, "first"), services => RefreshAsync(services, "second"));

        Assert.IsType<ConcurrencyConflictException>(refused);
        var session = await module.ReadAsync(FindSessionAsync);
        Assert.Equal(["first"], session.Tokens.Where(t => t.IsActive(Later)).Select(t => t.TokenHash));

        async Task<UserSession> FindSessionAsync(IServiceProvider services) =>
            (await services.GetRequiredService<IUserSessionRepository>().FindByClientIdAsync(clientId))!;

        async Task RefreshAsync(IServiceProvider services, string newToken) =>
            Assert.Equal(RefreshOutcome.Refreshed, (await FindSessionAsync(services)).Refresh("old", newToken, Later, Lifetime));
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

    private static Client NewPhone() =>
        Client.Register(new UserId(Guid.NewGuid()), ClientKind.PluginHost, ClientDeviceType.Phone, null, 0, IdentityData.Now);
}
