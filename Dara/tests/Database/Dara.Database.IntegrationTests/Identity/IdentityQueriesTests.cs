using Dara.Database.IntegrationTests.Hosting;
using Dara.Database.IntegrationTests.SqlServer;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Clients.Queries.GetAccountClients;
using Dara.Modules.Identity.Application.Clients.Queries.GetRecentlyRevokedClients;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.GetUsers;
using Dara.Modules.Identity.Application.UserSessions.Queries.GetRecentlyEndedSignIns;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.UserSessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Database.IntegrationTests.Identity;

// the lists of the module as sql
public class IdentityQueriesTests(LocalDbInstance server)
{
    [Fact]
    public async Task ClientsOfAnAccountAreListedOldestFirstWithTheRevokedOnesOnRequest()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var userId = new UserId(Guid.NewGuid());
        var (tablet, phone, revoked) = (NewClient(userId, 3), NewClient(userId, 1), NewClient(userId, 2));
        revoked.Revoke(IdentityData.Now.AddHours(1));
        await module.AddAsync(tablet, phone, revoked, NewClient(new UserId(Guid.NewGuid()), 0));

        var active = await module.QueryAsync<GetAccountClientsQuery, List<ClientDto>>(new GetAccountClientsQuery(userId.Value, false));
        var all = await module.QueryAsync<GetAccountClientsQuery, List<ClientDto>>(new GetAccountClientsQuery(userId.Value, true));

        Assert.Equal([phone.Id.Value, tablet.Id.Value], active.Select(c => c.ClientId));
        Assert.Equal([phone.Id.Value, revoked.Id.Value, tablet.Id.Value], all.Select(c => c.ClientId));
    }

    // the api sends a time without its zone when it is not marked as utc, and a client then shows it as its local time
    [Fact]
    public async Task TimesReadFromTheDatabaseAreUtc()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var phone = NewClient(new UserId(Guid.NewGuid()), 0);
        await module.AddAsync(phone);

        var client = Assert.Single(await module.QueryAsync<GetAccountClientsQuery, List<ClientDto>>(new GetAccountClientsQuery(phone.UserId.Value, false)));

        Assert.Equal((IdentityData.Now, DateTimeKind.Utc), (client.RegisteredAt, client.RegisteredAt.Kind));
    }

    // the host refuses the tokens of these clients after a restart, also of one revoked in the last tick of the window
    [Fact]
    public async Task ClientsRevokedSinceTheGivenTimeAreFound()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var since = IdentityData.Now.AddHours(1);
        var (before, exactly) = (NewClient(new UserId(Guid.NewGuid()), 0), NewClient(new UserId(Guid.NewGuid()), 0));
        before.Revoke(since.AddTicks(-1));
        exactly.Revoke(since);
        await module.AddAsync(before, exactly, NewClient(new UserId(Guid.NewGuid()), 0));

        var revoked = await module.QueryAsync<GetRecentlyRevokedClientsQuery, List<(Guid ClientId, DateTime RevokedAt)>>(new GetRecentlyRevokedClientsQuery(since));

        Assert.Equal([(exactly.Id.Value, since)], revoked);
    }

    // the host refuses the tokens of an earlier sign-in of these clients after a restart; a session that is over counts from
    // its end, an open one from its last sign-in
    [Fact]
    public async Task SignInsEndedSinceTheGivenTimeAreFound()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var since = IdentityData.Now.AddHours(1);
        var (old, signedInAgain, signedOut, longOver) = (NewSession(), NewSession(), NewSession(), NewSession());
        signedInAgain.SignIn("again", since, TimeSpan.FromDays(30));
        signedOut.SignOut(since.AddMinutes(1));
        longOver.SignOut(since.AddTicks(-1));
        await module.AddAsync(old, signedInAgain, signedOut, longOver);

        var ended = await module.QueryAsync<GetRecentlyEndedSignInsQuery, List<(Guid ClientId, DateTime EndedAt)>>(new GetRecentlyEndedSignInsQuery(since));

        Assert.Equal(new[] { (signedInAgain.ClientId.Value, since), (signedOut.ClientId.Value, since.AddMinutes(1)) }.ToHashSet(), ended.ToHashSet());
    }

    [Fact]
    public async Task AccountsAskedForAreListedByLogin()
    {
        await using var module = await SqlModule.CreateAsync(server, ModuleSchema.Identity);
        var ids = new Dictionary<string, Guid>();
        await module.SaveAsync(async services =>
        {
            foreach (var login in new[] { "carol", "alice", "bob" })
            {
                var user = IdentityData.NewUser(services, login);
                ids[login] = user.Id.Value;
                await services.GetRequiredService<DbContext>().AddAsync(user, TestContext.Current.CancellationToken);
            }
        });

        var users = await module.QueryAsync<GetUsersQuery, List<UserSummaryDto>>(new GetUsersQuery([ids["carol"], ids["alice"], Guid.NewGuid()]));

        Assert.Equal([(ids["alice"], "alice"), (ids["carol"], "carol")], users.Select(u => (u.UserId, u.Login)));
    }

    private static Client NewClient(UserId userId, int minute) =>
        Client.Register(userId, ClientKind.PluginHost, ClientDeviceType.Phone, null, 0, IdentityData.Now.AddMinutes(minute));

    private static UserSession NewSession() =>
        UserSession.Start(new ClientId(Guid.NewGuid()), new UserId(Guid.NewGuid()), Guid.NewGuid().ToString(), IdentityData.Now, TimeSpan.FromDays(30));
}
