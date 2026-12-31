using Dara.Modules.Identity.Application.PanelSignIns.Authentication;
using Dara.Modules.Identity.Application.PanelSignIns.Commands.SignOutAccount;
using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.Users.Commands.RegisterUser;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.GetUser;
using Dara.Modules.Identity.Application.Users.Queries.GetUsers;
using Dara.Modules.Identity.Domain.PanelSignIns;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Domain.Users.Rules;
using Microsoft.Extensions.DependencyInjection;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Identity.IntegrationTests;

// accounts and the sessions of the account panel; clients are in ClientCommandsTests
public class IdentityCommandsTests
{
    private static readonly TimeSpan Moment = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task RegisterStoresANormalizedLoginAndOnlyAHashOfThePassword()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);

        var userId = await host.ExecuteAsync<RegisterUserCommand, Guid>(new RegisterUserCommand(" Alice.B ", "Alice@Test.local", IdentityModuleHost.Password));

        var user = await host.ReadAsync(r => r.Query<User>().Single());
        Assert.Equal(userId, user.Id.Value);
        Assert.Equal("alice.b", user.Login);
        Assert.Equal("ALICE@TEST.LOCAL", user.NormalizedEmail);
        Assert.DoesNotContain(IdentityModuleHost.Password, user.PasswordHash);

        var users = await host.QueryAsync<GetUsersQuery, List<UserSummaryDto>>(new GetUsersQuery([userId, Guid.NewGuid()]));
        Assert.Equal([new UserSummaryDto(userId, "alice.b")], users);
    }

    // the account and its main client are two subjects with other ids; every sign-in of the panel acts as that client
    [Fact]
    public async Task NewAccountGetsItsMainClientWithItsOwnId()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");

        var user = await host.QueryAsync<GetUserQuery, UserDto?>(new GetUserQuery(userId));
        var first = await host.SignInAccountAsync("alice");
        var second = await host.SignInAccountAsync("alice");

        Assert.NotNull(user);
        Assert.NotEqual(userId, user.MainClientId);
        Assert.Equal(user.MainClientId, first.MainClientId);
        Assert.Equal(user.MainClientId, second.MainClientId);
        Assert.NotEqual(first.PanelSignInId, second.PanelSignInId);
        var main = Assert.Single(user.Clients);
        Assert.Equal((user.MainClientId, "Basic", true), (main.ClientId, main.Kind, main.IsMain));
    }

    [Fact]
    public async Task RegisterRefusesATakenLoginOrEMailWhateverTheCase()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        await host.RegisterAsync("alice");

        await AssertBrokenAsync<LoginMustBeUniqueRule>(() =>
            host.ExecuteAsync<RegisterUserCommand, Guid>(new RegisterUserCommand("ALICE", "other@test.local", IdentityModuleHost.Password)));
        await AssertBrokenAsync<EmailMustBeUniqueRule>(() =>
            host.ExecuteAsync<RegisterUserCommand, Guid>(new RegisterUserCommand("bob", "ALICE@test.local", IdentityModuleHost.Password)));
    }

    [Fact]
    public async Task WrongPasswordAndUnknownLoginGiveTheSameError()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        await host.RegisterAsync("alice");

        var wrongPassword = await host.SignInAccountAsync("alice", "wrong-password");
        var unknownLogin = await host.SignInAccountAsync("nobody");

        Assert.Equal(AuthError.InvalidCredentials, wrongPassword.Error);
        Assert.Equal(AuthError.InvalidCredentials, unknownLogin.Error);
        Assert.Empty(await host.ReadAsync(r => r.Query<PanelSignIn>().ToList()));
    }

    [Fact]
    public async Task PanelSignInIsValidUntilItsSignOut()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var userId = await host.RegisterAsync("alice");
        var account = await host.SignInAccountAsync("alice");
        var other = await host.SignInAccountAsync("alice");

        Assert.True(account.Succeeded);
        Assert.Equal(userId, account.UserId);
        Assert.Equal(userId, await host.AuthenticateAsync(account.PanelSignInId));

        await host.ExecuteAsync(new SignOutAccountCommand(userId, account.PanelSignInId));

        Assert.Null(await host.AuthenticateAsync(account.PanelSignInId));
        Assert.Equal(userId, await host.AuthenticateAsync(other.PanelSignInId));
        Assert.Null(await host.AuthenticateAsync(Guid.NewGuid()));
    }

    // the time of the answer would tell which logins exist
    [Theory]
    [InlineData("nobody", IdentityModuleHost.Password)]
    [InlineData("alice", "wrong-password")]
    [InlineData("alice", null)]
    [InlineData(null, IdentityModuleHost.Password)]
    public async Task RefusedSignInAlwaysCostsOnePasswordCheck(string? login, string? password)
    {
        await using var host = IdentityModuleHost.Create();
        await host.RegisterAsync("alice");
        await using var scope = host.Root.CreateAsyncScope();
        var hasher = new RecordingHasher(scope.ServiceProvider.GetRequiredService<IPasswordHasher>());
        var verifier = new CredentialsVerifier(scope.ServiceProvider.GetRequiredService<IUserRepository>(), hasher);

        Assert.Null(await verifier.VerifyAsync(login, password, host.Now));

        // the work depends only on the settings in the hash, the same for a login that does not exist
        Assert.Equal(SettingsOf(hasher.Hash("any")), SettingsOf(Assert.Single(hasher.Checked)));
    }

    // a request can name any sign-in, only the account it belongs to ends it
    [Fact]
    public async Task SignOutNamingTheSignInOfAnotherAccountLeavesIt()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");
        var panel = await host.SignInAccountAsync("alice");

        await host.ExecuteAsync(new SignOutAccountCommand(bob, panel.PanelSignInId));

        Assert.Equal(alice, await host.AuthenticateAsync(panel.PanelSignInId));
    }

    [Fact]
    public async Task PanelSignInEndsAfterThirtyDaysWithoutARequest()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var used = await host.SignInAccountAsync("alice");
        var forgotten = await host.SignInAccountAsync("alice");

        host.Clock.Advance(TimeSpan.FromDays(30) - Moment);
        Assert.Equal(alice, await host.AuthenticateAsync(used.PanelSignInId));

        host.Clock.Advance(Moment);
        Assert.Null(await host.AuthenticateAsync(forgotten.PanelSignInId));
        Assert.Equal(alice, await host.AuthenticateAsync(used.PanelSignInId));
    }

    // nothing else cleans the rows of browsers that never come back
    [Fact]
    public async Task NextSignInRemovesTheSignInsOfTheAccountThatAreOver()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        await host.RegisterAsync("bob");
        var forgottenOfBob = await host.SignInAccountAsync("bob");
        await host.SignInAccountAsync("alice");
        host.Clock.Advance(TimeSpan.FromDays(30));
        var valid = await host.SignInAccountAsync("alice");
        var signedOut = await host.SignInAccountAsync("alice");
        await host.ExecuteAsync(new SignOutAccountCommand(alice, signedOut.PanelSignInId));

        var next = await host.SignInAccountAsync("alice");

        var left = await host.ReadAsync(r => r.Query<PanelSignIn>().Select(s => s.Id.Value).ToList());
        Assert.Equivalent(new[] { forgottenOfBob.PanelSignInId, valid.PanelSignInId, next.PanelSignInId }, left, strict: true);
    }

    // a use is saved at most every five minutes, so the thirty days may count from up to five minutes before the last request
    [Theory]
    [InlineData(299, false)]
    [InlineData(300, true)]
    public async Task ThirtyDaysCountFromTheLastSavedRequest(int secondsUntilRequest, bool stillSignedIn)
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        await host.RegisterAsync("alice");
        var panel = await host.SignInAccountAsync("alice");
        var signedInAt = host.Now;

        host.Clock.Advance(TimeSpan.FromSeconds(secondsUntilRequest));
        Assert.NotNull(await host.AuthenticateAsync(panel.PanelSignInId));

        host.Clock.Advance(signedInAt.AddDays(30) - host.Now);
        Assert.Equal(stillSignedIn, await host.AuthenticateAsync(panel.PanelSignInId) != null);
    }

    // version, function, number of iterations and length of the salt, then come the salt and the key
    private static byte[] SettingsOf(string passwordHash) => Convert.FromBase64String(passwordHash)[..13];

    private class RecordingHasher(IPasswordHasher hasher) : IPasswordHasher
    {
        // the hashes passwords were compared with
        public List<string> Checked { get; } = [];

        public string Hash(string password) => hasher.Hash(password);

        public PasswordCheck Verify(string passwordHash, string password)
        {
            Checked.Add(passwordHash);
            return hasher.Verify(passwordHash, password);
        }
    }
}
