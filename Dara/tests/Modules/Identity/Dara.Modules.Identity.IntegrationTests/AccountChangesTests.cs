using Dara.Modules.Identity.Application.Results;
using Dara.Modules.Identity.Application.Users.Commands.ChangeAccountEmail;
using Dara.Modules.Identity.Application.Users.Commands.ChangeAccountPassword;
using Dara.Modules.Identity.Application.Users.Commands.RegisterUser;
using Dara.Modules.Identity.Application.Users.Queries.Dtos;
using Dara.Modules.Identity.Application.Users.Queries.GetAccount;
using Dara.Modules.Identity.Domain.Users.Rules;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Identity.IntegrationTests;

// the owner changes the password and the e-mail of the account in the panel
public class AccountChangesTests
{
    private const string OldPassword = IdentityModuleHost.Password;
    private const string NewPassword = "another-password-2";

    [Fact]
    public async Task AfterAChangeOnlyTheNewPasswordSignsIn()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        await host.RegisterAsync("bob");
        var panel = await host.SignInAccountAsync("alice");

        await host.ExecuteAsync(new ChangeAccountPasswordCommand(alice, panel.PanelSignInId, OldPassword, NewPassword));

        Assert.True((await host.SignInAccountAsync("alice", NewPassword)).Succeeded);
        Assert.Equal(AuthError.InvalidCredentials, (await host.SignInAccountAsync("alice", OldPassword)).Error);
        Assert.True((await host.SignInAccountAsync("bob", OldPassword)).Succeeded);
    }

    // somebody who knows the old password is thrown out of the panel, the owner and the devices stay signed in
    [Fact]
    public async Task ChangeOfThePasswordEndsOnlyTheOtherPanelSignInsOfTheAccount()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");
        var phone = await host.RegisterClientAsync(alice, "phone");
        var current = await host.SignInAccountAsync("alice");
        var other = await host.SignInAccountAsync("alice");
        var bobsPanel = await host.SignInAccountAsync("bob");

        await host.ExecuteAsync(new ChangeAccountPasswordCommand(alice, current.PanelSignInId, OldPassword, NewPassword));

        Assert.Equal(alice, await host.AuthenticateAsync(current.PanelSignInId));
        Assert.Null(await host.AuthenticateAsync(other.PanelSignInId));
        Assert.Equal(bob, await host.AuthenticateAsync(bobsPanel.PanelSignInId));
        Assert.True((await host.RefreshAsync(phone.RefreshToken!)).Succeeded);
    }

    // a code made with the old password would let a device in for some minutes more
    [Fact]
    public async Task ChangeOfThePasswordCancelsTheOpenCodesOfTheAccount()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");
        var phone = await host.RegisterClientAsync(alice, "phone");
        var panel = await host.SignInAccountAsync("alice");
        var registration = await host.CreateRegistrationCodeAsync(alice);
        var login = await host.IssueLoginCodeAsync(alice, phone.ClientId);
        var ofBob = await host.CreateRegistrationCodeAsync(bob);

        await host.ExecuteAsync(new ChangeAccountPasswordCommand(alice, panel.PanelSignInId, OldPassword, NewPassword));

        Assert.Equal(AuthError.InvalidRegistrationCode, (await host.RegisterClientWithCodeAsync(registration.Code)).Error);
        Assert.Equal(AuthError.InvalidLoginCode, (await host.SignInWithCodeAsync(login.Code)).Error);
        Assert.True((await host.RegisterClientWithCodeAsync(ofBob.Code)).Succeeded);
    }

    [Fact]
    public async Task ChangeOfThePasswordNeverTouchesThePanelOfAnotherAccount()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");
        var named = await host.SignInAccountAsync("bob");
        var second = await host.SignInAccountAsync("bob");

        await host.ExecuteAsync(new ChangeAccountPasswordCommand(alice, named.PanelSignInId, OldPassword, NewPassword));

        Assert.Equal(bob, await host.AuthenticateAsync(named.PanelSignInId));
        Assert.Equal(bob, await host.AuthenticateAsync(second.PanelSignInId));
    }

    // an unlocked panel is not enough to take the account over
    [Fact]
    public async Task WithoutTheCurrentPasswordNothingOfTheAccountChanges()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var panel = await host.SignInAccountAsync("alice");
        var other = await host.SignInAccountAsync("alice");

        await AssertBrokenAsync<CurrentPasswordMustMatchRule>(() =>
            host.ExecuteAsync(new ChangeAccountPasswordCommand(alice, panel.PanelSignInId, "guessed-password", NewPassword)));
        await AssertBrokenAsync<CurrentPasswordMustMatchRule>(() =>
            host.ExecuteAsync(new ChangeAccountEmailCommand(alice, "guessed-password", "thief@test.local")));

        Assert.Equal(AuthError.InvalidCredentials, (await host.SignInAccountAsync("alice", NewPassword)).Error);
        Assert.True((await host.SignInAccountAsync("alice", OldPassword)).Succeeded);
        Assert.Equal(alice, await host.AuthenticateAsync(other.PanelSignInId));
        Assert.Equal("alice@test.local", (await GetAccountAsync(host, alice))!.Email);
    }

    // refused after the current password was accepted, so the command must not save a part of the change
    [Fact]
    public async Task TooShortNewPasswordLeavesTheOldOneAndTheSignIns()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var panel = await host.SignInAccountAsync("alice");
        var other = await host.SignInAccountAsync("alice");

        await AssertBrokenAsync<PasswordMustMeetPolicyRule>(() =>
            host.ExecuteAsync(new ChangeAccountPasswordCommand(alice, panel.PanelSignInId, OldPassword, "7-chars")));

        Assert.True((await host.SignInAccountAsync("alice", OldPassword)).Succeeded);
        Assert.Equal(alice, await host.AuthenticateAsync(other.PanelSignInId));
    }

    [Fact]
    public async Task ChangedEmailIsShownAndTheOldOneIsFree()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");

        await host.ExecuteAsync(new ChangeAccountEmailCommand(alice, OldPassword, " Alice@New.local "));

        Assert.Equal(new AccountDto(alice, "alice", "Alice@New.local"), await GetAccountAsync(host, alice));
        await AssertBrokenAsync<EmailMustBeUniqueRule>(() => RegisterAsync(host, "bob", "alice@new.LOCAL"));
        var carol = await RegisterAsync(host, "carol", "alice@test.local");
        Assert.Equal("alice@test.local", (await GetAccountAsync(host, carol))!.Email);
    }

    [Fact]
    public async Task EmailOfAnotherAccountIsRefusedWhateverTheCase()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        await host.RegisterAsync("bob");

        await AssertBrokenAsync<EmailMustBeUniqueRule>(() =>
            host.ExecuteAsync(new ChangeAccountEmailCommand(alice, OldPassword, "BOB@test.local")));

        Assert.Equal("alice@test.local", (await GetAccountAsync(host, alice))!.Email);
    }

    // the address is taken only by the account itself
    [Fact]
    public async Task OwnerMayWriteTheSameEmailWithOtherLetters()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");

        await host.ExecuteAsync(new ChangeAccountEmailCommand(alice, OldPassword, "Alice@test.local"));

        Assert.Equal("Alice@test.local", (await GetAccountAsync(host, alice))!.Email);
    }

    [Fact]
    public async Task EveryAccountReadsItsOwnDataAndAnUnknownOneNothing()
    {
        await using var host = await IdentityModuleHost.StartAsync(TestContext.Current.CancellationToken);
        var alice = await host.RegisterAsync("alice");
        var bob = await host.RegisterAsync("bob");

        Assert.Equal(new AccountDto(alice, "alice", "alice@test.local"), await GetAccountAsync(host, alice));
        Assert.Equal(new AccountDto(bob, "bob", "bob@test.local"), await GetAccountAsync(host, bob));
        Assert.Null(await GetAccountAsync(host, Guid.NewGuid()));
    }

    private static Task<AccountDto?> GetAccountAsync(IdentityModuleHost host, Guid userId) =>
        host.QueryAsync<GetAccountQuery, AccountDto?>(new GetAccountQuery(userId));

    private static Task<Guid> RegisterAsync(IdentityModuleHost host, string login, string email) =>
        host.ExecuteAsync<RegisterUserCommand, Guid>(new RegisterUserCommand(login, email, OldPassword));
}
