using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.Modules.Identity.Application.Clients.Commands.RenameClient;
using Dara.Modules.Identity.Application.Clients.Commands.RevokeClient;
using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Application.Clients.Queries.GetAccountClients;
using Dara.Modules.Identity.Application.Clients.Queries.GetClient;
using Dara.Modules.Identity.Application.Options;
using Dara.Modules.Identity.Application.Ports;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.UserSessions.Commands.SignOutClient;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Identity.IntegrationTests;

// clients of an account: registration with a code of the panel, login codes, refresh tokens, changes and revocation
public class ClientCommandsTests
{
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task RegistrationCodeRegistersOneClientWithItsSessionAndOnlyHashesAreStored()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");

        var code = await host.CreateRegistrationCodeAsync(userId);
        Assert.Equal(8, code.Code.Length);
        Assert.All(code.Code, c => Assert.DoesNotContain(c.ToString(), "01ILO"));
        var codeHash = await host.ReadAsync(r => r.Query<User>().Single().ClientRegistrationCodes.Single().Hash);
        Assert.NotEqual(code.Code, codeHash);

        // typed by a person: small letters and a dash in the middle are fine
        var client = await host.RegisterClientWithCodeAsync($"{code.Code[..4].ToLowerInvariant()}-{code.Code[4..]}", "phone", null);

        Assert.True(client.Succeeded);
        Assert.Equal(userId, client.UserId);
        Assert.NotEqual(Guid.Empty, client.ClientId);
        var user = await host.ReadAsync(r => r.Query<User>().Single());
        Assert.Empty(user.ClientRegistrationCodes);
        var registered = await host.ReadAsync(r => r.Query<Client>().Single(c => !c.IsMain));
        Assert.Equal(client.ClientId, registered.Id.Value);
        Assert.Equal(ClientDeviceType.Phone, registered.DeviceType);
        Assert.Equal("Phone 1", registered.Name);

        var session = await host.ReadAsync(r => r.Query<UserSession>().Single());
        Assert.Equal(client.ClientId, session.ClientId.Value);
        Assert.DoesNotContain(client.RefreshToken, session.Tokens.Select(t => t.TokenHash));
    }

    [Fact]
    public async Task RegistrationCodeIsUsedOnceAndAnUnknownOneIsInvalid()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var code = await host.CreateRegistrationCodeAsync(userId);

        Assert.True((await host.RegisterClientWithCodeAsync(code.Code)).Succeeded);
        Assert.Equal(AuthError.InvalidRegistrationCode, (await host.RegisterClientWithCodeAsync(code.Code)).Error);
        Assert.Equal(AuthError.InvalidRegistrationCode, (await host.RegisterClientWithCodeAsync("")).Error);
        Assert.Equal(AuthError.InvalidRegistrationCode, (await host.RegisterClientWithCodeAsync("ABCDEFGH")).Error);
    }

    // the person corrects the mistake and does not go back to the panel for another code
    [Fact]
    public async Task RefusedRegistrationLeavesTheCode()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var code = await host.CreateRegistrationCodeAsync(await host.RegisterAsync("alice"));

        Assert.Equal(AuthError.InvalidClientKind, (await host.RegisterClientWithCodeAsync(code.Code, kind: "Robot")).Error);
        await AssertBrokenAsync<ClientNameMustBeValidRule>(
            () => host.RegisterClientWithCodeAsync(code.Code, name: new string('a', ClientNameMustBeValidRule.MaxLength + 1)));

        Assert.True((await host.RegisterClientWithCodeAsync(code.Code)).Succeeded);
    }

    // a revoked one counts too, so the history of the account has no two devices with one name
    [Fact]
    public async Task DevicesWithoutANameAreNumberedWithinTheirType()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        await host.RegisterClientAsync(alice, "phone");
        var second = await host.RegisterClientAsync(alice, "phone");
        await host.RegisterClientAsync(alice, "pc");
        await host.ExecuteAsync(new RevokeClientCommand(alice, second.ClientId));

        var third = await host.RegisterClientAsync(alice, "phone");

        Assert.Equal("Phone 3", await host.ReadAsync(r => r.Query<Client>().AsEnumerable().Single(c => c.Id.Value == third.ClientId).Name));
    }

    [Fact]
    public async Task RegistrationCodeWorksForTenMinutes()
    {
        await using var host = await StartWithoutCleanupAsync();
        var alice = await host.RegisterAsync("alice");
        var used = await host.CreateRegistrationCodeAsync(alice);
        var late = await host.CreateRegistrationCodeAsync(alice);
        Assert.Equal(host.Now.AddMinutes(10), used.ExpiresAt);

        host.Clock.Advance(TimeSpan.FromMinutes(10) - Moment);
        Assert.True((await host.RegisterClientWithCodeAsync(used.Code)).Succeeded);

        host.Clock.Advance(Moment);
        Assert.Equal(AuthError.InvalidRegistrationCode, (await host.RegisterClientWithCodeAsync(late.Code)).Error);
    }

    [Fact]
    public async Task LoginCodeSignsInAnExistingClientAndEndsTheTokensOfTheEarlierCopy()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var registered = await host.RegisterClientAsync(userId);

        var code = await host.IssueLoginCodeAsync(userId, registered.ClientId);
        var signedIn = await host.SignInWithCodeAsync(code.Code.ToLowerInvariant());

        Assert.True(signedIn.Succeeded);
        Assert.Equal(registered.ClientId, signedIn.ClientId);
        Assert.Equal(AuthError.RefreshRevoked, (await host.RefreshAsync(registered.RefreshToken!)).Error);
        Assert.True((await host.RefreshAsync(signedIn.RefreshToken!)).Succeeded);
        Assert.Null(await host.ReadAsync(r => r.Query<Client>().Single(c => !c.IsMain).LoginCode));
    }

    [Fact]
    public async Task LoginCodeIsUsedOnceAndANewOneReplacesTheOldOne()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var client = await host.RegisterClientAsync(userId);

        var first = await host.IssueLoginCodeAsync(userId, client.ClientId);
        var second = await host.IssueLoginCodeAsync(userId, client.ClientId);

        Assert.Equal(AuthError.InvalidLoginCode, (await host.SignInWithCodeAsync(first.Code)).Error);
        Assert.True((await host.SignInWithCodeAsync(second.Code)).Succeeded);
        Assert.Equal(AuthError.InvalidLoginCode, (await host.SignInWithCodeAsync(second.Code)).Error);
        Assert.Equal(AuthError.InvalidLoginCode, (await host.SignInWithCodeAsync("")).Error);
    }

    [Fact]
    public async Task LoginCodeWorksForTenMinutes()
    {
        await using var host = await StartWithoutCleanupAsync();
        var alice = await host.RegisterAsync("alice");
        var phone = await host.RegisterClientAsync(alice, "phone");
        var computer = await host.RegisterClientAsync(alice, "pc");
        var used = await host.IssueLoginCodeAsync(alice, phone.ClientId);
        var late = await host.IssueLoginCodeAsync(alice, computer.ClientId);
        Assert.Equal(host.Now.AddMinutes(10), used.ExpiresAt);

        host.Clock.Advance(TimeSpan.FromMinutes(10) - Moment);
        Assert.True((await host.SignInWithCodeAsync(used.Code)).Succeeded);

        host.Clock.Advance(Moment);
        Assert.Equal(AuthError.InvalidLoginCode, (await host.SignInWithCodeAsync(late.Code)).Error);
        Assert.True((await host.RefreshAsync(computer.RefreshToken!)).Succeeded);
    }

    [Fact]
    public async Task RefreshRotatesTheTokenAndAReusedTokenEndsTheSession()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var client = await host.RegisterClientAsync(userId);

        var refreshed = await host.RefreshAsync(client.RefreshToken!);
        Assert.True(refreshed.Succeeded);
        Assert.Equal(client.ClientId, refreshed.ClientId);
        Assert.Equal(userId, refreshed.UserId);
        Assert.NotEqual(client.RefreshToken, refreshed.RefreshToken);

        host.Clock.Advance(new IdentityOptions().RefreshTokenGracePeriod);
        var reused = await host.RefreshAsync(client.RefreshToken!);
        Assert.Equal(AuthError.RefreshReused, reused.Error);

        // the token issued before the reuse was found is revoked with the whole session
        var afterReuse = await host.RefreshAsync(refreshed.RefreshToken!);
        Assert.Equal(AuthError.RefreshRevoked, afterReuse.Error);
    }

    [Fact]
    public async Task SignedOutClientCannotRefreshButSignsInWithALoginCode()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var client = await host.RegisterClientAsync(userId);

        await host.ExecuteAsync(new SignOutClientCommand(userId, client.ClientId));

        Assert.Equal(AuthError.RefreshRevoked, (await host.RefreshAsync(client.RefreshToken!)).Error);
        Assert.True((await host.SignInClientAsync(userId, client.ClientId)).Succeeded);
    }

    [Fact]
    public async Task SignOutOfAnotherAccountLeavesTheSession()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var aliceId = await host.RegisterAsync("alice");
        var bobId = await host.RegisterAsync("bob");
        var client = await host.RegisterClientAsync(aliceId);

        await host.ExecuteAsync(new SignOutClientCommand(bobId, client.ClientId));

        Assert.True((await host.RefreshAsync(client.RefreshToken!)).Succeeded);
    }

    [Fact]
    public async Task RevokedClientCannotRefreshNorUseItsCodeNorGetANewOneNorChange()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var client = await host.RegisterClientAsync(userId);
        var openCode = await host.IssueLoginCodeAsync(userId, client.ClientId);

        await host.ExecuteAsync(new RevokeClientCommand(userId, client.ClientId));

        Assert.Equal(AuthError.RefreshRevoked, (await host.RefreshAsync(client.RefreshToken!)).Error);
        Assert.Equal(AuthError.InvalidLoginCode, (await host.SignInWithCodeAsync(openCode.Code)).Error);
        await AssertBrokenAsync<ClientMustNotBeRevokedRule>(() => host.IssueLoginCodeAsync(userId, client.ClientId));
        await AssertBrokenAsync<ClientMustNotBeRevokedRule>(() =>
            host.ExecuteAsync(new RenameClientCommand(userId, client.ClientId, "Other")));
        Assert.NotNull(await host.ReadAsync(r => r.Query<UserSession>().Single().RevokedAt));
    }

    [Fact]
    public async Task NewNameIsShownEverywhereTheAccountSeesItsClients()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");
        host.Clock.Advance(Moment);
        var computer = await host.RegisterClientAsync(alice, "pc", "Desk");
        host.Clock.Advance(Moment);
        var phone = await host.RegisterClientAsync(alice, "phone");

        await host.ExecuteAsync(new RenameClientCommand(alice, computer.ClientId, "  Work PC "));

        (Guid, string, string)[] expected = [(computer.ClientId, "Work PC", "Pc"), (phone.ClientId, "Phone 1", "Phone")];
        foreach (var includeRevoked in new[] { false, true })
        {
            var clients = await GetClientsAsync(host, alice, includeRevoked);
            Assert.Equal([true, false, false], clients.Select(c => c.IsMain));
            Assert.Equal(expected, clients.Skip(1).Select(c => (c.ClientId, c.Name, c.ClientDeviceType)));
            Assert.True(Assert.Single(await GetClientsAsync(host, bob, includeRevoked)).IsMain);
        }

        Assert.Equal("Work PC", (await host.QueryAsync<GetClientQuery, ClientDto?>(new GetClientQuery(computer.ClientId)))!.Name);
        Assert.Null(await host.QueryAsync<GetClientQuery, ClientDto?>(new GetClientQuery(Guid.NewGuid())));
    }

    // the date is what the app plans its next refresh with; every new token starts the thirty days again
    [Fact]
    public async Task RefreshTokenWorksForThirtyDaysAndEveryNewOneAsLong()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var registered = await host.RegisterClientAsync(alice);
        Assert.Equal(host.Now.AddDays(30), registered.RefreshTokenExpiresAt);

        host.Clock.Advance(TimeSpan.FromDays(30) - Moment);
        var refreshed = await host.RefreshAsync(registered.RefreshToken!);
        Assert.True(refreshed.Succeeded);
        Assert.Equal(host.Now.AddDays(30), refreshed.RefreshTokenExpiresAt);

        host.Clock.Advance(TimeSpan.FromDays(30) - Moment);
        var again = await host.RefreshAsync(refreshed.RefreshToken!);
        Assert.True(again.Succeeded);

        host.Clock.Advance(TimeSpan.FromDays(30));
        Assert.Equal(AuthError.RefreshExpired, (await host.RefreshAsync(again.RefreshToken!)).Error);

        var signedIn = await host.SignInClientAsync(alice, registered.ClientId);
        Assert.Equal(host.Now.AddDays(30), signedIn.RefreshTokenExpiresAt);
        host.Clock.Advance(TimeSpan.FromDays(30) - Moment);
        Assert.True((await host.RefreshAsync(signedIn.RefreshToken!)).Succeeded);
    }

    [Fact]
    public async Task UnknownRefreshTokenIsInvalid()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AuthError.RefreshInvalid, (await host.RefreshAsync("not-a-token")).Error);
        Assert.Equal(AuthError.RefreshInvalid, (await host.RefreshAsync("")).Error);
    }

    // the caller learns about the conflict and does not get a second token; the version itself is a matter of SQL Server
    [Fact]
    public async Task RefreshOfASessionChangedInTheMeantimeIsAConflict()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var client = await host.RegisterClientAsync(userId);

        await using var first = host.Root.CreateAsyncScope();
        await using var second = host.Root.CreateAsyncScope();
        var tokens = first.ServiceProvider.GetRequiredService<IRefreshTokenFactory>();
        var hash = tokens.Hash(client.RefreshToken!);
        host.Clock.Advance(Moment);
        var now = host.Now;

        var firstSession = await first.ServiceProvider.GetRequiredService<IUserSessionRepository>().FindByTokenHashAsync(hash);
        var secondSession = await second.ServiceProvider.GetRequiredService<IUserSessionRepository>().FindByTokenHashAsync(hash);
        Assert.Equal(RefreshOutcome.Refreshed, firstSession!.Refresh(hash, tokens.Create().Hash, now, TimeSpan.FromDays(1), TimeSpan.FromMinutes(1)));
        Assert.Equal(RefreshOutcome.Refreshed, secondSession!.Refresh(hash, tokens.Create().Hash, now, TimeSpan.FromDays(1), TimeSpan.FromMinutes(1)));

        // SQL Server gives the row a new RowVersion on every save, the provider of the tests keeps null: the first save
        // sets one by hand, so the second one meets another version than it read
        first.ServiceProvider.GetRequiredService<IdentityContext>().Entry(firstSession).Property("RowVersion").CurrentValue = new byte[] { 1 };
        await first.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => second.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync());
    }

    // the cleanup would remove an expired code before the test tries it
    private static Task<IdentityModuleHost> StartWithoutCleanupAsync() =>
        IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken, new IdentityOptions { ExpiredClientCodesInterval = TimeSpan.FromDays(1) });

    private static Task<List<ClientDto>> GetClientsAsync(IdentityModuleHost host, Guid userId, bool includeRevoked) =>
        host.QueryAsync<GetAccountClientsQuery, List<ClientDto>>(new GetAccountClientsQuery(userId, includeRevoked));
}
