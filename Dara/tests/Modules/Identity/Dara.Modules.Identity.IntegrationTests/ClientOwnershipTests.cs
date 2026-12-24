using Dara.Modules.Identity.Application.Clients.Commands.RenameClient;
using Dara.Modules.Identity.Application.Clients.Commands.RevokeClient;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Clients.Queries.GetAccountClients;
using Dara.Modules.Identity.Application.Clients.Queries.GetRecentlyRevokedClients;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.UserSessions.Commands.RefreshSession;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.GetUser;
using Dara.Modules.Identity.Domain.Clients.Rules;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Identity.IntegrationTests;

// who may change which client, and who learns that a client was revoked
public class ClientOwnershipTests
{
    [Fact]
    public async Task ClientsOfAnotherAccountCannotBeChangedNorToldFromUnknownOnes()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");
        var phone = await host.RegisterClientAsync(alice, "phone", "Alice's phone");
        var before = await GetClientsAsync(host, alice);
        var panel = before.Single(c => c.IsMain).ClientId;

        // the panel of the other account, its device and an id that nobody has
        foreach (var clientId in new[] { panel, phone.ClientId, Guid.NewGuid() })
        {
            await AssertBrokenAsync<ClientMustBelongToUserRule>(() => host.ExecuteAsync(new RenameClientCommand(bob, clientId, "Bob's now")));
            await AssertBrokenAsync<ClientMustBelongToUserRule>(() => host.ExecuteAsync(new RevokeClientCommand(bob, clientId)));
            Assert.Equal(AuthError.ClientNotFound, (await host.IssueLoginCodeAsync(bob, clientId)).Error);
        }

        Assert.Equal(before, await GetClientsAsync(host, alice));
        Assert.True((await host.ExecuteAsync<RefreshSessionCommand, ClientTokensResult>(new RefreshSessionCommand(phone.RefreshToken!))).Succeeded);
    }

    // the account would be left without its panel
    [Fact]
    public async Task PanelOfTheAccountCannotBeRenamedNorRevoked()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var signIn = await host.SignInAccountAsync("alice");

        await AssertBrokenAsync<ClientMustNotBeMainRule>(() => host.ExecuteAsync(new RenameClientCommand(alice, signIn.MainClientId, "Other")));
        await AssertBrokenAsync<ClientMustNotBeMainRule>(() => host.ExecuteAsync(new RevokeClientCommand(alice, signIn.MainClientId)));

        var panel = Assert.Single(await GetClientsAsync(host, alice));
        Assert.Equal(("alice", false), (panel.Name, panel.IsRevoked));
        Assert.Equal(alice, await host.AuthenticateAsync(signIn.PanelSignInId));
    }

    [Fact]
    public async Task RevokedClientDisappearsFromTheAccountAndStaysInItsHistory()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var phone = await host.RegisterClientAsync(alice, "phone", "Phone");
        var computer = await host.RegisterClientAsync(alice, "pc", "Computer");

        await host.ExecuteAsync(new RevokeClientCommand(alice, phone.ClientId));

        var account = await host.QueryAsync<GetUserQuery, UserDto?>(new GetUserQuery(alice));
        Assert.Equal(["alice", "Computer"], account!.Clients.Select(c => c.Name));
        var active = await host.QueryAsync<GetAccountClientsQuery, List<ClientDto>>(new GetAccountClientsQuery(alice, IncludeRevoked: false));
        Assert.Equal(["alice", "Computer"], active.Select(c => c.Name));
        Assert.Equal([("alice", false), ("Phone", true), ("Computer", false)], (await GetClientsAsync(host, alice)).Select(c => (c.Name, c.IsRevoked)));
        Assert.Equal(computer.ClientId, active[1].ClientId);
    }

    // the host asks at its start: the access token of such a client may still be valid
    [Fact]
    public async Task HostLearnsAboutTheClientsOfAllAccountsRevokedSinceTheGivenTime()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");
        var phone = await host.RegisterClientAsync(alice, "phone");
        await host.RegisterClientAsync(alice, "pc");
        var tablet = await host.RegisterClientAsync(bob, "tablet");
        Assert.Empty(await GetRevokedSinceAsync(host, DateTime.MinValue));

        await host.ExecuteAsync(new RevokeClientCommand(alice, phone.ClientId));
        await host.ExecuteAsync(new RevokeClientCommand(bob, tablet.ClientId));

        var all = await GetRevokedSinceAsync(host, DateTime.MinValue);
        Assert.Equal(new[] { phone.ClientId, tablet.ClientId }.Order(), all.Select(c => c.ClientId).Order());

        // exactly at the given time still counts, a moment earlier does not
        var phoneRevokedAt = (await GetClientsAsync(host, alice)).Single(c => c.ClientId == phone.ClientId).RevokedAt!.Value;
        Assert.Contains((phone.ClientId, phoneRevokedAt), await GetRevokedSinceAsync(host, phoneRevokedAt));
        Assert.DoesNotContain(phone.ClientId, (await GetRevokedSinceAsync(host, phoneRevokedAt.AddTicks(1))).Select(c => c.ClientId));
    }

    private static Task<List<ClientDto>> GetClientsAsync(IdentityModuleHost host, Guid userId) =>
        host.QueryAsync<GetAccountClientsQuery, List<ClientDto>>(new GetAccountClientsQuery(userId, IncludeRevoked: true));

    private static Task<List<(Guid ClientId, DateTime RevokedAt)>> GetRevokedSinceAsync(IdentityModuleHost host, DateTime since) =>
        host.QueryAsync<GetRecentlyRevokedClientsQuery, List<(Guid ClientId, DateTime RevokedAt)>>(new GetRecentlyRevokedClientsQuery(since));
}
