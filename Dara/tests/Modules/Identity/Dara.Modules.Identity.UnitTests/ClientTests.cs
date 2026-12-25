using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.Clients.Events;
using Dara.Modules.Identity.Domain.Clients.Kinds;
using Dara.Modules.Identity.Domain.Clients.Rules;
using Dara.Modules.Identity.Domain.Users;
using Dara.Modules.Identity.UnitTests.Fakes;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Identity.UnitTests;

// the clients of an account: a client registers with a one-time code of the panel, the main client comes with the
// account; each is its own aggregate
public class ClientTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Moment = TimeSpan.FromTicks(1);
    private static readonly UserId UserId = new(Guid.NewGuid());

    private static User NewUser(string login = "alice")
    {
        var user = User.Register(login, login + "@test.local", "password-1234", new ClientId(Guid.NewGuid()), Now, new FakePasswordHasher(), new FakeUniquenessChecker());
        user.ClearDomainEvents();
        return user;
    }

    private static Client Register(ClientDeviceType type = ClientDeviceType.Pc, string? name = null, int sameTypeCount = 0, UserId? userId = null)
    {
        var client = Client.Register(userId ?? UserId, ClientKind.PluginHost, type, name, sameTypeCount, Now);
        client.ClearDomainEvents();
        return client;
    }

    [Fact]
    public void RegistrationCodeIsUsedOnce()
    {
        var user = NewUser();
        user.CreateClientRegistrationCode("r1", Now, CodeLifetime);

        Assert.True(user.UseClientRegistrationCode("r1", Now.AddMinutes(1)));
        Assert.Empty(user.ClientRegistrationCodes);
        Assert.False(user.UseClientRegistrationCode("r1", Now.AddMinutes(2)));
    }

    [Fact]
    public void UnknownRegistrationCodeIsRefusedAndLeavesTheOpenOne()
    {
        var user = NewUser();
        user.CreateClientRegistrationCode("r1", Now, CodeLifetime);

        Assert.False(user.UseClientRegistrationCode("other", Now));

        Assert.True(user.UseClientRegistrationCode("r1", Now));
    }

    [Fact]
    public void RegistrationCodeWorksUntilItsLifetimeIsOver()
    {
        var user = NewUser();
        user.CreateClientRegistrationCode("r1", Now, CodeLifetime);
        user.CreateClientRegistrationCode("r2", Now, CodeLifetime);

        Assert.True(user.UseClientRegistrationCode("r1", Now + CodeLifetime - Moment));
        Assert.False(user.UseClientRegistrationCode("r2", Now + CodeLifetime));
    }

    [Fact]
    public void NewRegistrationCodeRemovesExpiredOnesAndKeepsOpenOnes()
    {
        var user = NewUser();
        user.CreateClientRegistrationCode("r1", Now, CodeLifetime);
        user.CreateClientRegistrationCode("r2", Now.AddMinutes(5), CodeLifetime);

        user.CreateClientRegistrationCode("r3", Now + CodeLifetime, CodeLifetime);

        Assert.Equal(["r2", "r3"], user.ClientRegistrationCodes.Select(c => c.Hash));
    }

    [Fact]
    public void RegisteredClientRaisesItsEvent()
    {
        var client = Client.Register(UserId, ClientKind.Basic, ClientDeviceType.Phone, " My phone ", 0, Now);

        Assert.Equal(UserId, client.UserId);
        Assert.Equal(ClientKind.Basic, client.Kind);
        Assert.False(client.IsMain);
        Assert.Equal("My phone", client.Name);
        Assert.Equal(ClientDeviceType.Phone, client.DeviceType);
        var registered = Assert.IsType<ClientRegisteredDomainEvent>(Assert.Single(client.DomainEvents));
        Assert.Equal((client.Id, ClientKind.Basic, "My phone", false), (registered.ClientId, registered.Kind, registered.Name, registered.IsMain));
    }

    // the count of clients of the type in the account (revoked ones too) comes from the application
    [Fact]
    public void EmptyNameGetsTheLabelOfTheTypeWithTheNextNumber()
    {
        Assert.Equal("PC 1", Register(ClientDeviceType.Pc).Name);
        Assert.Equal("PC 2", Register(ClientDeviceType.Pc, " ", sameTypeCount: 1).Name);
        Assert.Equal("Phone 1", Register(ClientDeviceType.Phone).Name);
    }

    // the longest name is 50 characters without the spaces around it
    [Fact]
    public void NameAtRegistrationHasAtMostFiftyCharacters()
    {
        Assert.Equal(new string('n', 50), Register(name: $" {new string('n', 50)} ").Name);
        AssertBroken<ClientNameMustBeValidRule>(() => Register(name: new string('n', 51)));
        AssertBroken<ClientNameMustBeValidRule>(() => Register(name: "two\nlines"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public void NewNameHasOneToFiftyCharacters(int length)
    {
        var client = Register();

        client.Rename(new string('n', length));

        Assert.Equal(new string('n', length), client.Name);
    }

    public static TheoryData<string> InvalidNames => new("", "   ", new string('n', 51), "two\nlines");

    [Theory]
    [MemberData(nameof(InvalidNames))]
    public void InvalidNewNameLeavesTheOldOne(string name)
    {
        var client = Register(name: "Laptop");

        AssertBroken<ClientNameMustBeValidRule>(() => client.Rename(name));

        Assert.Equal("Laptop", client.Name);
        Assert.Empty(client.DomainEvents);
    }

    [Fact]
    public void LoginCodeSignsInItsClientOnce()
    {
        var client = Register();
        client.IssueLoginCode("l1", Now, CodeLifetime);

        Assert.True(client.HasLoginCode("l1"));
        Assert.True(client.ConsumeLoginCode("l1", Now.AddMinutes(1)));
        Assert.Null(client.LoginCode);
        Assert.False(client.ConsumeLoginCode("l1", Now.AddMinutes(2)));
    }

    [Fact]
    public void NewLoginCodeReplacesTheOldOne()
    {
        var client = Register();
        client.IssueLoginCode("l1", Now, CodeLifetime);
        client.IssueLoginCode("l2", Now, CodeLifetime);

        Assert.False(client.ConsumeLoginCode("l1", Now));
        Assert.True(client.ConsumeLoginCode("l2", Now));
    }

    [Fact]
    public void LoginCodeWorksUntilItsLifetimeIsOver()
    {
        var early = Register();
        var late = Register();
        early.IssueLoginCode("l1", Now, CodeLifetime);
        late.IssueLoginCode("l2", Now, CodeLifetime);

        Assert.True(early.ConsumeLoginCode("l1", Now + CodeLifetime - Moment));
        Assert.False(late.ConsumeLoginCode("l2", Now + CodeLifetime));
    }

    [Fact]
    public void RenameRaisesAnEventOnlyOnAChange()
    {
        var client = Register();

        client.Rename(" Laptop ");
        client.Rename("Laptop");

        Assert.Equal("Laptop", client.Name);
        Assert.IsType<ClientRenamedDomainEvent>(Assert.Single(client.DomainEvents));
    }

    [Fact]
    public void ClientOfAnotherAccountIsRefused()
    {
        var bobsClient = Register(userId: new UserId(Guid.NewGuid()));

        AssertBroken<ClientMustBelongToUserRule>(() => bobsClient.EnsureOwnedBy(UserId));
        bobsClient.EnsureOwnedBy(bobsClient.UserId);
    }

    [Fact]
    public void RevokedClientLosesItsCodeAndTakesNoChange()
    {
        var client = Register();
        client.IssueLoginCode("l1", Now, CodeLifetime);

        client.Revoke(Now);

        Assert.True(client.IsRevoked);
        Assert.Null(client.LoginCode);
        Assert.IsType<ClientRevokedDomainEvent>(Assert.Single(client.DomainEvents));
        Assert.False(client.HasLoginCode("l1"));
        AssertBroken<ClientMustNotBeRevokedRule>(() => client.Revoke(Now));
        AssertBroken<ClientMustNotBeRevokedRule>(() => client.Rename("Other"));
        AssertBroken<ClientMustNotBeRevokedRule>(() => client.IssueLoginCode("l2", Now, CodeLifetime));
        AssertBroken<ClientMustNotBeRevokedRule>(() => client.ConsumeLoginCode("l1", Now));
    }

    // the main client comes with the account, keeps its name and lives as long as the account
    [Fact]
    public void MainClientTakesNoChange()
    {
        var mainClientId = new ClientId(Guid.NewGuid());
        var main = Client.CreateMain(mainClientId, UserId, "owner", Now);

        Assert.Equal(mainClientId, main.Id);
        Assert.Equal(ClientKind.Basic, main.Kind);
        Assert.True(main.IsMain);
        var registered = Assert.IsType<ClientRegisteredDomainEvent>(Assert.Single(main.DomainEvents));
        Assert.Equal((mainClientId, UserId, true), (registered.ClientId, registered.UserId, registered.IsMain));
        Assert.False(main.HasLoginCode("l1"));
        AssertBroken<ClientMustNotBeMainRule>(() => main.Revoke(Now));
        AssertBroken<ClientMustNotBeMainRule>(() => main.Rename("Other"));
        AssertBroken<ClientMustNotBeMainRule>(() => main.IssueLoginCode("l1", Now, CodeLifetime));
        AssertBroken<ClientMustNotBeMainRule>(() => main.ConsumeLoginCode("l1", Now));
    }
}
