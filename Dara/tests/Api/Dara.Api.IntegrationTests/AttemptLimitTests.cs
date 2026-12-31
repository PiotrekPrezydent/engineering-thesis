using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Groups.Values;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Identity.Values;

namespace Dara.Api.IntegrationTests;

// ten attempts in a minute, so nobody guesses a password or a code; every test has its own host, because the attempts
// of one address are counted together
public class AttemptLimitTests
{
    private const int Limit = 10;
    private const int LimitOfAddress = 50;

    [Theory]
    [InlineData("anna")]
    // the same for a login nobody has, so the limit does not say which accounts exist
    [InlineData("nobody")]
    public async Task EleventhPasswordInAMinuteIsNotEvenChecked(string login)
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);
        await host.RegisterAccountAsync("ben");
        var attempts = 0;
        if (login == "anna")
        {
            // a right password is an attempt too
            await host.RegisterAccountAsync("anna");
            attempts = 1;
        }

        for (; attempts < Limit; attempts++)
            (await SignInAsync(host, login, "wrong password")).ShouldBe(401, "invalid_credentials");

        ShouldBeTooMany(await SignInAsync(host, login, TestHost.Password));
        // another way to write the same login gives no new attempts
        ShouldBeTooMany(await SignInAsync(host, login.ToUpperInvariant(), TestHost.Password));
        // the mistakes of one person do not stop the others at the same address
        (await SignInAsync(host, "ben", TestHost.Password)).ShouldBe(204);
    }

    // one password tried on many accounts: no login reaches its own limit
    [Fact]
    public async Task ManyLoginsShareTheAttemptsOfAnAddress()
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);
        await host.RegisterAccountAsync("anna");

        // the registration of anna signed in once
        for (var attempt = 1; attempt < LimitOfAddress; attempt++)
            (await SignInAsync(host, $"guess{attempt}", "wrong password")).ShouldBe(401, "invalid_credentials");

        ShouldBeTooMany(await SignInAsync(host, "anna", TestHost.Password));
        // another route of the same address has its own attempts
        (await RegisterAsync(host)).ShouldBe(401, "invalid_registration_code");
    }

    // both changes check the current password, so they share the attempts
    [Fact]
    public async Task CurrentPasswordIsCountedForTheWholeAccount()
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);
        var anna = await host.RegisterAccountAsync("anna");
        var other = await host.RegisterAccountAsync("ben");

        for (var attempt = 0; attempt < Limit; attempt++)
            (await (attempt % 2 == 0 ? ChangePasswordAsync(anna.Panel, "wrong password") : ChangeEmailAsync(anna.Panel, "wrong password")))
                .ShouldBe(403, "invalid_password");

        ShouldBeTooMany(await ChangePasswordAsync(anna.Panel, TestHost.Password));
        ShouldBeTooMany(await ChangeEmailAsync(anna.Panel, TestHost.Password));
        (await ChangeEmailAsync(other.Panel, TestHost.Password)).ShouldBe(204);

        static Task<Answer> ChangePasswordAsync(Caller caller, string password) =>
            caller.PutAsync(AccountRoutes.Password, new ChangeAccountPasswordRequest(password, "a new long password"));

        static Task<Answer> ChangeEmailAsync(Caller caller, string password) =>
            caller.PutAsync(AccountRoutes.Email, new ChangeAccountEmailRequest(password, $"{Guid.NewGuid():N}@example.com"));
    }

    [Fact]
    public async Task CodesOfDevicesShareTheAttemptsOfAnAddress()
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);

        for (var attempt = 0; attempt < Limit; attempt++)
        {
            if (attempt % 2 == 0)
                (await RegisterAsync(host)).ShouldBe(401, "invalid_registration_code");
            else
                (await host.Anonymous.PostAsync(AuthRoutes.ClientLogin, new SignInClientRequest("wrong"))).ShouldBe(401, "invalid_login_code");
        }

        ShouldBeTooMany(await RegisterAsync(host));
        ShouldBeTooMany(await host.Anonymous.PostAsync(AuthRoutes.ClientLogin, new SignInClientRequest("wrong")));
    }

    // a caller changes the address inside its own network for every attempt; the other caller is in another one
    [Theory]
    [InlineData("2001:db8:1:1::", "2001:db8:1:2::1")]
    // the same ipv4 address written in both ways, the last part stays
    [InlineData("203.0.113.7", "203.0.113.8")]
    public async Task AddressesOfOneCallerShareTheAttempts(string caller, string other)
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken, behindProxy: true);
        var isNetwork = caller.EndsWith("::");

        for (var attempt = 0; attempt < Limit; attempt++)
            (await RegisterAsync(host, AddressOf(attempt))).ShouldBe(401, "invalid_registration_code");

        ShouldBeTooMany(await RegisterAsync(host, AddressOf(Limit)));
        (await RegisterAsync(host, other)).ShouldBe(401, "invalid_registration_code");

        string AddressOf(int attempt) => isNetwork ? $"{caller}{attempt + 1:x}" : attempt % 2 == 0 ? caller : $"::ffff:{caller}";
    }

    // without a proxy the header is only a text of the caller
    [Fact]
    public async Task AddressInAHeaderGivesNoNewAttempts()
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);

        for (var attempt = 0; attempt < Limit; attempt++)
            (await RegisterAsync(host, $"203.0.113.{attempt}")).ShouldBe(401, "invalid_registration_code");

        ShouldBeTooMany(await RegisterAsync(host, "198.51.100.1"));
    }

    [Fact]
    public async Task JoinCodesAreCountedForTheWholeAccount()
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);
        var owner = await host.RegisterAccountAsync("anna");
        var guesser = await host.RegisterAccountAsync("ben");
        var phone = await host.RegisterDeviceAsync(guesser, "Phone");
        var laptop = await host.RegisterDeviceAsync(guesser, "Laptop");
        var other = await host.RegisterAccountAsync("carol");
        var group = (await owner.Panel.PostAsync(GroupRoutes.Groups, new CreateGroupRequest("Holidays"))).Read<CreateGroupResponse>();

        for (var attempt = 0; attempt < Limit; attempt++)
            (await JoinAsync(phone.Caller, "wrong")).ShouldBe(403, "invalid_join_code");

        ShouldBeTooMany(await JoinAsync(phone.Caller, group.JoinCode));
        ShouldBeTooMany(await JoinAsync(laptop.Caller, group.JoinCode));
        (await JoinAsync(other.Panel, group.JoinCode)).ShouldBe(204);

        Task<Answer> JoinAsync(Caller caller, string code) => caller.PostAsync(GroupRoutes.Join(group.GroupId), new JoinGroupRequest(code));
    }

    // every prompt costs a call of the model; a chat message costs nothing
    [Fact]
    public async Task PromptsAreCountedForTheWholeAccount()
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);
        var owner = await host.RegisterAccountAsync("anna");
        var phone = await host.RegisterDeviceAsync(owner, "Phone");
        var other = await host.RegisterAccountAsync("ben");
        var group = await owner.Panel.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Holidays"));
        foreach (var member in new[] { phone.Caller, other.Panel })
            (await member.PostAsync(GroupRoutes.Join(group.GroupId), new JoinGroupRequest(group.JoinCode))).ShouldBe(204);
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        // the group has no agent, so every prompt is refused, and a refused one is an attempt too
        for (var attempt = 0; attempt < Limit; attempt++)
            (await SendAsync(attempt % 2 == 0 ? owner.Panel : phone.Caller, MessageChannels.Agent)).ShouldBe(409, "agent_not_configured");

        ShouldBeTooMany(await SendAsync(owner.Panel, MessageChannels.Agent));
        ShouldBeTooMany(await SendAsync(phone.Caller, MessageChannels.Agent));
        (await SendAsync(phone.Caller, MessageChannels.Chat)).ShouldBe(201);
        (await SendAsync(other.Panel, MessageChannels.Agent)).ShouldBe(409, "agent_not_configured");

        Task<Answer> SendAsync(Caller caller, string channel) =>
            caller.PostAsync(GroupRoutes.Messages(group.GroupId), new SendGroupMessageRequest(channel, "What is the time?"));
    }

    // a refused question about a foreign group calls no model, so it takes nothing from the prompts of the account
    [Fact]
    public async Task PromptsToAForeignGroupAreNotCounted()
    {
        await using var host = await TestHost.StartWithAttemptLimitsAsync(TestContext.Current.CancellationToken);
        var owner = await host.RegisterAccountAsync("anna");
        var stranger = await host.RegisterAccountAsync("ben");
        var foreign = await owner.Panel.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Holidays"));
        var own = await stranger.Panel.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Work"));
        await host.Modules.WaitForEmptyQueuesAsync(TestContext.Current.CancellationToken);

        for (var attempt = 0; attempt < Limit + 1; attempt++)
            (await AskAsync(foreign.GroupId)).ShouldBe(404, "not_found");

        (await AskAsync(own.GroupId)).ShouldBe(409, "agent_not_configured");

        Task<Answer> AskAsync(Guid groupId) =>
            stranger.Panel.PostAsync(GroupRoutes.Messages(groupId), new SendGroupMessageRequest(MessageChannels.Agent, "What is the time?"));
    }

    private static void ShouldBeTooMany(Answer answer)
    {
        answer.ShouldBe(429, "too_many_requests");
        Assert.InRange(answer.RetryAfter!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
    }

    private static Task<Answer> SignInAsync(TestHost host, string login, string password) =>
        host.Anonymous.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest(login, password));

    private static Task<Answer> RegisterAsync(TestHost host, string? address = null) =>
        (host.Anonymous with { ForwardedFor = address }).PostAsync(AuthRoutes.ClientRegister, new RegisterClientRequest("wrong", ClientKinds.Basic, null, null));
}
