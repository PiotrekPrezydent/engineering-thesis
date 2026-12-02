using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dara.Server.SystemTests.Hosting;
using Dara.Shared.Contracts.Account;
using Dara.Shared.Contracts.Auth;
using Dara.Shared.Contracts.Clients;
using Dara.Shared.Contracts.Errors;

namespace Dara.Server.SystemTests.ClientServer;

// the account panel reads its account and changes the e-mail and the password with the current password
public class AccountEndpointsTests
{
    private const string NewPassword = "new-password-2";

    [Fact]
    public async Task ThePanelReadsItsAccount()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        var userId = await host.RegisterAsync("acc-read");
        var cookie = await host.SignInAccountAsync("acc-read");

        var response = await host.SendAsPanelAsync(HttpMethod.Get, AccountRoutes.Account, cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new AccountResponse(userId, "acc-read", "acc-read@test.local"), await response.Content.ReadFromJsonAsync<AccountResponse>(cancellationToken));
    }

    [Fact]
    public async Task AWrongPasswordRefusesTheEMailChange()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await host.RegisterAsync("acc-mail-wrong");
        var cookie = await host.SignInAccountAsync("acc-mail-wrong");

        var response = await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Email, cookie, new ChangeEmailRequest("wrong-password", "new@test.local"));

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, ApiErrorCodes.Forbidden);
        Assert.Equal("acc-mail-wrong@test.local", (await ReadAccountAsync(host, cookie, cancellationToken)).Email);
    }

    [Fact]
    public async Task TheEMailChangesWithTheCurrentPassword()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await host.RegisterAsync("acc-mail");
        var cookie = await host.SignInAccountAsync("acc-mail");

        var response = await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Email, cookie, new ChangeEmailRequest(ModulesHost.TestPassword, "new@test.local"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("new@test.local", (await ReadAccountAsync(host, cookie, cancellationToken)).Email);
    }

    [Fact]
    public async Task ATakenOrInvalidEMailIsARuleBroken()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await host.RegisterAsync("acc-mail-taken");
        await host.RegisterAsync("acc-mail-other");
        var cookie = await host.SignInAccountAsync("acc-mail-taken");

        var taken = await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Email, cookie, new ChangeEmailRequest(ModulesHost.TestPassword, "acc-mail-other@test.local"));
        var invalid = await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Email, cookie, new ChangeEmailRequest(ModulesHost.TestPassword, "not-an-email"));

        await AssertProblemAsync(taken, HttpStatusCode.BadRequest, ApiErrorCodes.RuleBroken, requireRule: true);
        await AssertProblemAsync(invalid, HttpStatusCode.BadRequest, ApiErrorCodes.RuleBroken, requireRule: true);
        Assert.Equal("acc-mail-taken@test.local", (await ReadAccountAsync(host, cookie, cancellationToken)).Email);
    }

    [Fact]
    public async Task AWrongCurrentPasswordRefusesThePasswordChange()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await host.RegisterAsync("acc-pass-wrong");
        var cookie = await host.SignInAccountAsync("acc-pass-wrong");

        var response = await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Password, cookie, new ChangePasswordRequest("wrong-password", NewPassword));

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, ApiErrorCodes.Forbidden);
        Assert.Equal(HttpStatusCode.OK, (await host.LoginAsync(new LoginRequest("acc-pass-wrong", ModulesHost.TestPassword))).StatusCode);
    }

    [Fact]
    public async Task ATooShortNewPasswordIsARuleBroken()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await host.RegisterAsync("acc-pass-short");
        var cookie = await host.SignInAccountAsync("acc-pass-short");

        var response = await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Password, cookie, new ChangePasswordRequest(ModulesHost.TestPassword, "short"));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, ApiErrorCodes.RuleBroken, requireRule: true);
        Assert.Equal(HttpStatusCode.OK, (await host.LoginAsync(new LoginRequest("acc-pass-short", ModulesHost.TestPassword))).StatusCode);
    }

    [Fact]
    public async Task ThePasswordChangeEndsTheOtherPanelSignInsOnly()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var host = await AppHubTestHost.StartAsync(cancellationToken);
        await host.RegisterAsync("acc-pass");
        var device = await host.RegisterClientAsync("acc-pass");
        var cookie = await host.SignInAccountAsync("acc-pass");
        var otherCookie = await host.SignInAccountAsync("acc-pass");

        var response = await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Password, cookie, new ChangePasswordRequest(ModulesHost.TestPassword, NewPassword));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsPanelAsync(HttpMethod.Get, AccountRoutes.Account, otherCookie)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.SendAsPanelAsync(HttpMethod.Get, AccountRoutes.Account, cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsClientAsync(host, ClientRoutes.Current, device.AccessToken)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await host.LoginAsync(new LoginRequest("acc-pass", NewPassword))).StatusCode);
        await AssertProblemAsync(await host.LoginAsync(new LoginRequest("acc-pass", ModulesHost.TestPassword)), HttpStatusCode.Unauthorized, AuthErrorCodes.InvalidCredentials);
    }

    [Fact]
    public async Task TheRoutesNeedTheCookieOfThePanel()
    {
        await using var host = await AppHubTestHost.StartAsync(TestContext.Current.CancellationToken);
        await host.RegisterAsync("acc-auth");
        var device = await host.RegisterClientAsync("acc-auth");
        var email = new ChangeEmailRequest(ModulesHost.TestPassword, "new@test.local");
        var password = new ChangePasswordRequest(ModulesHost.TestPassword, NewPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsPanelAsync(HttpMethod.Get, AccountRoutes.Account, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Email, null, email)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsPanelAsync(HttpMethod.Put, AccountRoutes.Password, null, password)).StatusCode);

        // a client token is not the panel
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsClientAsync(host, AccountRoutes.Account, device.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsClientAsync(host, AccountRoutes.Email, device.AccessToken, email)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsClientAsync(host, AccountRoutes.Password, device.AccessToken, password)).StatusCode);
    }

    private static async Task<AccountResponse> ReadAccountAsync(AppHubTestHost host, string cookie, CancellationToken cancellationToken)
    {
        var response = await host.SendAsPanelAsync(HttpMethod.Get, AccountRoutes.Account, cookie);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AccountResponse>(cancellationToken))!;
    }

    private static async Task<HttpResponseMessage> SendAsClientAsync(AppHubTestHost host, string path, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Put, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body != null)
            request.Content = JsonContent.Create(body);

        return await host.Http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code, bool requireRule = false)
    {
        Assert.Equal(status, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        if (requireRule)
        {
            Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("rule").GetString()));
            Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("detail").GetString()));
        }
    }
}
