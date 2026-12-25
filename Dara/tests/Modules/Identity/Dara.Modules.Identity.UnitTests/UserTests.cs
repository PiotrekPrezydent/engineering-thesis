using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.Domain.Users.Events;
using Dara.Modules.Identity.Domain.Users.Passwords;
using Dara.Modules.Identity.Domain.Users.Rules;
using Dara.Modules.Identity.UnitTests.Fakes;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Identity.UnitTests;

public class UserTests
{
    private const string Password = "password-1";
    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
    private static readonly ClientId MainClientId = new(Guid.NewGuid());

    private readonly FakePasswordHasher _hasher = new();
    private readonly FakeUniquenessChecker _checker = new();

    [Fact]
    public void RegisterNormalizesTheLoginAndHashesThePassword()
    {
        var user = User.Register(" Alice ", " alice@test.local ", Password, MainClientId, Now, _hasher, _checker);

        Assert.Equal("alice", user.Login);
        Assert.Equal("alice@test.local", user.Email);
        Assert.Equal("ALICE@TEST.LOCAL", user.NormalizedEmail);
        Assert.Equal("hash:" + Password, user.PasswordHash);
        Assert.Equal(Now, user.RegisteredAt);
        var registered = Assert.IsType<UserRegisteredDomainEvent>(Assert.Single(user.DomainEvents));
        Assert.Equal((user.Id, MainClientId), (registered.UserId, registered.MainClientId));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(32)]
    public void LoginHasThreeToThirtyTwoCharacters(int length)
    {
        var login = new string('a', length);

        Assert.Equal(login, User.Register(login, "a@test.local", Password, MainClientId, Now, _hasher, _checker).Login);
    }

    [Theory]
    [InlineData("aa")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("a b c")]
    [InlineData("alice!")]
    public void RegisterRefusesALoginOfWrongFormat(string login)
    {
        AssertBroken<LoginMustHaveValidFormatRule>(() => User.Register(login, "a@test.local", Password, MainClientId, Now, _hasher, _checker));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("Alice <alice@test.local>")]
    public void RegisterRefusesAnEMailOfWrongFormat(string email)
    {
        AssertBroken<EmailMustHaveValidFormatRule>(() => User.Register("alice", email, Password, MainClientId, Now, _hasher, _checker));
    }

    [Fact]
    public void EmailHasAtMostTwoHundredFiftyFourCharacters()
    {
        var longest = new string('a', 249) + "@t.pl";
        Assert.Equal(254, longest.Length);

        Assert.Equal(longest, User.Register("alice", longest, Password, MainClientId, Now, _hasher, _checker).Email);
        AssertBroken<EmailMustHaveValidFormatRule>(() => User.Register("alice", "a" + longest, Password, MainClientId, Now, _hasher, _checker));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(128)]
    public void PasswordHasEightToOneHundredTwentyEightCharacters(int length)
    {
        var password = new string('p', length);
        var user = User.Register("alice", "a@test.local", password, MainClientId, Now, _hasher, _checker);
        Assert.Equal(PasswordCheck.Success, user.VerifyPassword(password, _hasher));

        var changed = new string('q', length);
        user.ChangePassword(password, changed, _hasher);
        Assert.Equal(PasswordCheck.Success, user.VerifyPassword(changed, _hasher));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(129)]
    public void RegisterRefusesAPasswordOutsideThePolicy(int length)
    {
        AssertBroken<PasswordMustMeetPolicyRule>(() => User.Register("alice", "a@test.local", new string('p', length), MainClientId, Now, _hasher, _checker));
    }

    [Fact]
    public void RegisterRefusesATakenLoginAndATakenEMail()
    {
        _checker.Logins.Add("alice");
        _checker.Emails.Add("BOB@TEST.LOCAL");

        AssertBroken<LoginMustBeUniqueRule>(() => User.Register("ALICE", "a@test.local", Password, MainClientId, Now, _hasher, _checker));
        AssertBroken<EmailMustBeUniqueRule>(() => User.Register("bob", "Bob@Test.local", Password, MainClientId, Now, _hasher, _checker));
    }

    [Fact]
    public void VerifyPasswordReplacesAnOldHash()
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, new FakePasswordHasher("old:"), _checker);

        Assert.Equal(PasswordCheck.Failed, user.VerifyPassword("wrong-password", _hasher));
        Assert.Equal("old:" + Password, user.PasswordHash);

        Assert.Equal(PasswordCheck.SuccessRehashNeeded, user.VerifyPassword(Password, _hasher));
        Assert.Equal("hash:" + Password, user.PasswordHash);
        Assert.Equal(PasswordCheck.Success, user.VerifyPassword(Password, _hasher));
    }

    [Fact]
    public void ChangeEMailTrimsAndNormalizesTheNewAddress()
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, _hasher, _checker);

        user.ChangeEmail(" New@Test.local ", Password, _hasher, _checker);

        Assert.Equal("New@Test.local", user.Email);
        Assert.Equal("NEW@TEST.LOCAL", user.NormalizedEmail);
    }

    [Fact]
    public void ChangeEMailRefusesAWrongCurrentPasswordBeforeAnythingElse()
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, _hasher, _checker);

        AssertBroken<CurrentPasswordMustMatchRule>(() => user.ChangeEmail("not-an-email", "wrong-password", _hasher, _checker));
        Assert.Equal("a@test.local", user.Email);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void ChangeEMailRefusesAnEMailOfWrongFormat(string email)
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, _hasher, _checker);

        AssertBroken<EmailMustHaveValidFormatRule>(() => user.ChangeEmail(email, Password, _hasher, _checker));
        Assert.Equal("a@test.local", user.Email);
    }

    [Fact]
    public void ChangeEMailRefusesATakenEMailButAcceptsItsOwn()
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, _hasher, _checker);
        _checker.Emails.Add("A@TEST.LOCAL");
        _checker.Emails.Add("BOB@TEST.LOCAL");

        AssertBroken<EmailMustBeUniqueRule>(() => user.ChangeEmail("Bob@Test.local", Password, _hasher, _checker));
        Assert.Equal("a@test.local", user.Email);

        user.ChangeEmail("A@Test.local", Password, _hasher, _checker);
        Assert.Equal("A@Test.local", user.Email);
    }

    [Fact]
    public void ChangePasswordHashesTheNewPassword()
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, _hasher, _checker);

        user.ChangePassword(Password, "password-2", _hasher);

        Assert.Equal("hash:password-2", user.PasswordHash);
        Assert.Equal(PasswordCheck.Success, user.VerifyPassword("password-2", _hasher));
    }

    [Fact]
    public void ChangePasswordRefusesAWrongCurrentPassword()
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, _hasher, _checker);

        AssertBroken<CurrentPasswordMustMatchRule>(() => user.ChangePassword("wrong-password", "password-2", _hasher));
        Assert.Equal("hash:" + Password, user.PasswordHash);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(129)]
    public void ChangePasswordRefusesANewPasswordOutsideThePolicy(int length)
    {
        var user = User.Register("alice", "a@test.local", Password, MainClientId, Now, _hasher, _checker);

        AssertBroken<PasswordMustMeetPolicyRule>(() => user.ChangePassword(Password, new string('p', length), _hasher));
        Assert.Equal("hash:" + Password, user.PasswordHash);
    }
}
