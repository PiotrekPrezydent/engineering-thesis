using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dara.Api.Authentication;
using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Requests;
using Dara.Contracts.Groups.Responses;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Identity.Values;
using Dara.Contracts.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dara.Api.IntegrationTests;

// signing in and out through the api: the cookie of the panel, the codes and the tokens of the devices
public class SignInTests(World world)
{
    [Theory]
    [InlineData("anna", "wrong password")]
    [InlineData("nobody-has-this-login", TestHost.Password)]
    public async Task WrongPasswordAndUnknownLoginLookTheSame(string login, string password)
    {
        var answer = await world.Host.Anonymous.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest(login, password));
        var known = await world.Host.Anonymous.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest("ben", "wrong password"));

        answer.ShouldBe(401, "invalid_credentials");
        Assert.Empty(answer.Cookies);
        Assert.Equal(known.BodyWithoutTraceId(), answer.BodyWithoutTraceId());
    }

    // a script of a page cannot read the cookie, and the browser sends it only over https and to its own site
    [Fact]
    public async Task CookieOfThePanelIsProtected()
    {
        var answer = await world.Host.Anonymous.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest("carol", TestHost.Password));

        var attributes = Assert.Single(answer.Cookies).Split(';', StringSplitOptions.TrimEntries).Skip(1).Select(a => a.ToLowerInvariant()).ToList();
        Assert.Contains("httponly", attributes);
        Assert.Contains("secure", attributes);
        Assert.Contains("samesite=strict", attributes);
    }

    [Fact]
    public async Task RegistrationCodeWorksOnce()
    {
        var code = (await world.Carol.Panel.PostAsync(ClientRoutes.RegistrationCodes)).Read<ClientCodeResponse>().Code;
        var request = new RegisterClientRequest(code, ClientKinds.Basic, null, "App");

        var tokens = await world.Host.Anonymous.PostAsync(AuthRoutes.ClientRegister, request);
        tokens.ShouldBe(200);
        var device = world.Host.Anonymous with { Token = tokens.Read<AuthTokensResponse>().AccessToken };
        Assert.Equal(world.Carol.Id, (await device.GetAsync<ClientResponse>(ClientRoutes.Me)).UserId);

        (await world.Host.Anonymous.PostAsync(AuthRoutes.ClientRegister, request)).ShouldBe(401, "invalid_registration_code");
    }

    [Fact]
    public async Task LoginCodeSignsInTheSameDevice()
    {
        var phone = await world.Host.RegisterDeviceAsync(world.Carol, "Reinstalled phone");
        var code = (await world.Carol.Panel.PostAsync(ClientRoutes.LoginCodes(phone.Id))).Read<ClientCodeResponse>().Code;

        var tokens = await world.Host.Anonymous.PostAsync(AuthRoutes.ClientLogin, new SignInClientRequest(code));

        tokens.ShouldBe(200);
        Assert.Equal(phone.Id, tokens.Read<AuthTokensResponse>().ClientId);
        (await world.Host.Anonymous.PostAsync(AuthRoutes.ClientLogin, new SignInClientRequest(code))).ShouldBe(401, "invalid_login_code");
    }

    // the access token of the earlier copy would work for minutes, and then both copies could run the same call
    [Fact]
    public async Task LoginCodeStopsTheEarlierCopyAtOnce()
    {
        var account = await world.Host.RegisterAccountAsync("two-copies");
        var phone = await world.Host.RegisterDeviceAsync(account, "Phone");
        var refreshed = (await RefreshAsync(phone.Tokens.RefreshToken)).Read<AuthTokensResponse>();
        await using var hub = await HubListener.ConnectAsync(phone.Caller);
        await using var acting = await HubListener.ConnectAsync(account.Panel, actAs: phone.Id);

        var copy = await SignInWithACodeAsync(world.Host, account, phone);

        (await phone.Caller.GetAsync(ClientRoutes.Me)).ShouldBe(401);
        (await (phone.Caller with { Token = refreshed.AccessToken }).GetAsync(ClientRoutes.Me)).ShouldBe(401);
        await hub.WaitUntilClosedAsync();
        // the new copy and the panel that acts for the device go on
        (await copy.GetAsync(ClientRoutes.Me)).ShouldBe(200);
        await using var copyHub = await HubListener.ConnectAsync(copy);
        Assert.True(acting.IsOpen);
    }

    [Fact]
    public async Task EndedSignInStaysOutAfterARestart()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var host = await TestHost.StartAsync(cancellationToken);
        try
        {
            var account = await host.RegisterAccountAsync("moved");
            var replaced = await host.RegisterDeviceAsync(account, "Phone with two copies");
            var signedOut = await host.RegisterDeviceAsync(account, "Phone that signs out");
            var copy = await SignInWithACodeAsync(host, account, replaced);
            (await signedOut.Caller.PostAsync(AuthRoutes.Logout)).ShouldBe(204);

            host = await host.RestartAsync(cancellationToken);

            (await (copy with { Http = host.Http }).GetAsync(ClientRoutes.Me)).ShouldBe(200);
            (await (replaced.Caller with { Http = host.Http }).GetAsync(ClientRoutes.Me)).ShouldBe(401);
            (await (signedOut.Caller with { Http = host.Http }).GetAsync(ClientRoutes.Me)).ShouldBe(401);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    // the first answer got lost on the way: the client sends the same token again and goes on
    [Fact]
    public async Task RefreshRepeatedAfterALostAnswerKeepsTheSession()
    {
        var phone = await world.Host.RegisterDeviceAsync(world.Carol, "Phone on a train");
        (await RefreshAsync(phone.Tokens.RefreshToken)).ShouldBe(200);

        var repeated = await RefreshAsync(phone.Tokens.RefreshToken);

        repeated.ShouldBe(200);
        (await RefreshAsync(repeated.Read<AuthTokensResponse>().RefreshToken)).ShouldBe(200);
    }

    // a stolen refresh token shows itself when both use it, then nobody goes on with that session
    [Fact]
    public async Task RefreshTokenUsedByTwoCopiesEndsTheSession()
    {
        var phone = await world.Host.RegisterDeviceAsync(world.Carol, "Refreshing phone");

        var refreshed = await RefreshAsync(phone.Tokens.RefreshToken);
        refreshed.ShouldBe(200);
        var next = refreshed.Read<AuthTokensResponse>();
        (await (world.Host.Anonymous with { Token = next.AccessToken }).GetAsync(ClientRoutes.Me)).ShouldBe(200);

        var copy = await RefreshAsync(phone.Tokens.RefreshToken);
        copy.ShouldBe(200);
        var copied = copy.Read<AuthTokensResponse>();
        await using var hub = await HubListener.ConnectAsync(world.Host.Anonymous with { Token = copied.AccessToken });
        (await RefreshAsync(next.RefreshToken)).ShouldBe(401, "refresh_reused");

        (await RefreshAsync(copied.RefreshToken)).ShouldBe(401, "refresh_revoked");
        (await (world.Host.Anonymous with { Token = copied.AccessToken }).GetAsync(ClientRoutes.Me)).ShouldBe(401);
        await hub.WaitUntilClosedAsync();
    }

    // the content is right in all three, only the signature is not the one of this host
    [Theory]
    [InlineData("HS256", "another key")]
    [InlineData("HS256", null)]
    [InlineData("none", null)]
    public async Task TokenNobodyIssuedIsRefused(string algorithm, string? key)
    {
        var payload = world.CarolsPhone.Tokens.AccessToken.Split('.')[1];
        var content = $"{Encode(Encoding.UTF8.GetBytes($$"""{"alg":"{{algorithm}}","typ":"JWT"}"""))}.{payload}";
        var signature = key is null ? "" : Encode(HMACSHA256.HashData(SHA256.HashData(Encoding.UTF8.GetBytes(key)), Encoding.UTF8.GetBytes(content)));

        (await (world.Host.Anonymous with { Token = $"{content}.{signature}" }).GetAsync(GroupRoutes.Groups)).ShouldBe(401);

        static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    // signed with the key of the host, so only the named value can be the reason
    [Theory]
    [InlineData(null, null, 200)]
    [InlineData("exp", -1, 401)]
    [InlineData("iss", "another server", 401)]
    [InlineData("aud", "another application", 401)]
    public async Task TokenOfTheHostWorksOnlyInItsTimeAndForThisApplication(string? claim, object? value, int status)
    {
        var claims = new JsonWebToken(world.CarolsPhone.Tokens.AccessToken).Claims.ToDictionary(c => c.Type, c => (object)c.Value);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        (claims["nbf"], claims["iat"], claims["exp"]) = (now - 60, now - 60, now + 60);
        if (claim is not null)
            claims[claim] = value is int seconds ? now + seconds : value!;

        var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(JsonSerializer.Serialize(claims),
            new SigningCredentials(world.Host.Services.GetRequiredService<JwtOptions>().CreateSigningKey(), SecurityAlgorithms.HmacSha256));

        (await (world.Host.Anonymous with { Token = token }).GetAsync(ClientRoutes.Me)).ShouldBe(status);
    }

    [Fact]
    public async Task SignOutEndsOneBrowserOfTheAccount()
    {
        var account = await world.Host.RegisterAccountAsync("signs-out");
        var other = await world.Host.SignInPanelAsync("signs-out");
        await using var hub = await HubListener.ConnectAsync(account.Panel);
        await using var otherHub = await HubListener.ConnectAsync(other);

        (await account.Panel.PostAsync(AuthRoutes.Logout)).ShouldBe(204);

        // the cookie the browser had before does not work any more, even when somebody kept it
        (await account.Panel.GetAsync(ClientRoutes.Me)).ShouldBe(401);
        await hub.WaitUntilClosedAsync();
        (await other.GetAsync(ClientRoutes.Me)).ShouldBe(200);
        await ShouldStillHearAsync(otherHub, other);
    }

    [Fact]
    public async Task SignOutOfADeviceEndsItsSession()
    {
        var phone = await world.Host.RegisterDeviceAsync(world.Carol, "Phone that signs out");
        await using var hub = await HubListener.ConnectAsync(phone.Caller);

        (await phone.Caller.PostAsync(AuthRoutes.Logout)).ShouldBe(204);

        (await RefreshAsync(phone.Tokens.RefreshToken)).ShouldBe(401);
        (await phone.Caller.GetAsync(ClientRoutes.Me)).ShouldBe(401);
        await hub.WaitUntilClosedAsync();
        // a login code opens the session again
        (await (await SignInWithACodeAsync(world.Host, world.Carol, phone)).GetAsync(ClientRoutes.Me)).ShouldBe(200);
    }

    [Fact]
    public async Task NewPasswordReplacesTheOldOne()
    {
        var account = await world.Host.RegisterAccountAsync("new-password");

        (await account.Panel.PutAsync(AccountRoutes.Password, new ChangeAccountPasswordRequest(TestHost.Password, "another good password"))).ShouldBe(204);

        (await world.Host.Anonymous.PostAsync(AuthRoutes.AccountLogin, new SignInAccountRequest("new-password", TestHost.Password))).ShouldBe(401, "invalid_credentials");
        await world.Host.SignInPanelAsync("new-password", "another good password");
    }

    // whoever knew the old password loses the browser and the signals it gets, the browser of the change and the devices stay
    [Fact]
    public async Task NewPasswordEndsTheOtherBrowsers()
    {
        var account = await world.Host.RegisterAccountAsync("ends-browsers");
        var phone = await world.Host.RegisterDeviceAsync(account, "Phone");
        var other = await world.Host.SignInPanelAsync("ends-browsers");
        await using var hub = await HubListener.ConnectAsync(account.Panel);
        await using var otherHub = await HubListener.ConnectAsync(other);
        await using var actingHub = await HubListener.ConnectAsync(other, actAs: phone.Id);
        await using var phoneHub = await HubListener.ConnectAsync(phone.Caller);

        (await account.Panel.PutAsync(AccountRoutes.Password, new ChangeAccountPasswordRequest(TestHost.Password, "another good password"))).ShouldBe(204);

        (await other.GetAsync(ClientRoutes.Me)).ShouldBe(401);
        await otherHub.WaitUntilClosedAsync();
        await actingHub.WaitUntilClosedAsync();
        (await account.Panel.GetAsync(ClientRoutes.Me)).ShouldBe(200);
        await ShouldStillHearAsync(hub, account.Panel);
        await ShouldStillHearAsync(phoneHub, phone.Caller);
    }

    // a signal proves it: a connection that is just being closed still looks open
    private static async Task ShouldStillHearAsync(HubListener hub, Caller caller)
    {
        var group = await caller.CreateAsync<CreateGroupResponse>(GroupRoutes.Groups, new CreateGroupRequest("Still here"));
        await hub.WaitForAsync(new GroupCreatedNotification(group.GroupId, "Still here"));
    }

    // a new copy of the app of a registered device
    private static async Task<Caller> SignInWithACodeAsync(TestHost host, Account account, Device device)
    {
        var code = (await account.Panel.PostAsync(ClientRoutes.LoginCodes(device.Id))).Read<ClientCodeResponse>().Code;
        var answer = await host.Anonymous.PostAsync(AuthRoutes.ClientLogin, new SignInClientRequest(code));
        answer.ShouldBe(200);
        return host.Anonymous with { Token = answer.Read<AuthTokensResponse>().AccessToken };
    }

    private Task<Answer> RefreshAsync(string token) => world.Host.Anonymous.PostAsync(AuthRoutes.Refresh, new RefreshSessionRequest(token));
}
