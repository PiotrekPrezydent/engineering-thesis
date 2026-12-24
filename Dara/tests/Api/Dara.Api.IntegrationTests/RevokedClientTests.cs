using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Groups.Routes;
using Dara.Contracts.Identity.Requests;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Notifications;

namespace Dara.Api.IntegrationTests;

// a revoked device still has an access token that would be valid for minutes, so the host has to stop it
public class RevokedClientTests(World world)
{
    [Fact]
    public async Task RevokedDeviceLosesAccessAtOnce()
    {
        var (account, phone) = await NewAccountAsync("revoked-at-once");
        (await phone.Caller.GetAsync(GroupRoutes.Groups)).ShouldBe(200);

        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);

        (await phone.Caller.GetAsync(GroupRoutes.Groups)).ShouldBe(401);
        (await world.Host.Anonymous.PostAsync(AuthRoutes.Refresh, new RefreshSessionRequest(phone.Tokens.RefreshToken))).ShouldBe(401);
        (await account.Panel.ActingFor(phone.Id).GetAsync(ClientRoutes.Me)).ShouldBe(400, "invalid_act_as");
        // the panel that did it goes on
        (await account.Panel.GetAsync(ClientRoutes.Me)).ShouldBe(200);
    }

    // right after the answer, when the rights of the account on the client may still be there
    [Fact]
    public async Task RevokedDeviceLooksLikeAMissingOne()
    {
        var (account, phone) = await NewAccountAsync("revoked-missing");
        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);

        var revoked = await account.Panel.GetAsync(ClientRoutes.Client(phone.Id));
        var missing = await account.Panel.GetAsync(ClientRoutes.Client(Guid.NewGuid()));

        revoked.ShouldBe(404, "not_found");
        Assert.Equal(missing.BodyWithoutTraceId(), revoked.BodyWithoutTraceId());
    }

    [Fact]
    public async Task RevokedDeviceStaysOutAfterARestart()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var host = await TestHost.StartAsync(cancellationToken);
        try
        {
            var account = await host.RegisterAccountAsync("dora");
            var lost = await host.RegisterDeviceAsync(account, "Lost phone");
            var kept = await host.RegisterDeviceAsync(account, "Kept phone");
            (await account.Panel.PostAsync(ClientRoutes.Revoke(lost.Id))).ShouldBe(204);

            host = await host.RestartAsync(cancellationToken);

            // the token of the other device proves that the new host still takes the tokens of the old one
            (await (kept.Caller with { Http = host.Http }).GetAsync(ClientRoutes.Me)).ShouldBe(200);
            (await (lost.Caller with { Http = host.Http }).GetAsync(ClientRoutes.Me)).ShouldBe(401);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    [Fact]
    public async Task RevocationClosesTheConnectionsOfTheDevice()
    {
        var (account, phone) = await NewAccountAsync("revoked-hub");
        await using var own = await HubListener.ConnectAsync(phone.Caller);
        await using var acting = await HubListener.ConnectAsync(account.Panel, actAs: phone.Id);
        await using var ordinary = await HubListener.ConnectAsync(account.Panel);

        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);

        await own.WaitUntilClosedAsync();
        await acting.WaitUntilClosedAsync();
        await ordinary.WaitForAsync(new ClientRevokedNotification(phone.Id));
        Assert.True(ordinary.IsOpen);
    }

    // a connection that starts while the client is revoked must not slip through between the two
    [Fact]
    public async Task ConnectionsOpenedDuringTheRevocationDoNotStay()
    {
        var (account, phone) = await NewAccountAsync("revoked-race");
        var before = await HubListener.ConnectAsync(phone.Caller);

        var connecting = Enumerable.Range(0, 30)
            .Select(i => TryConnectAsync(i % 2 == 0 ? phone.Caller : account.Panel.ActingFor(phone.Id)))
            .ToList();
        (await account.Panel.PostAsync(ClientRoutes.Revoke(phone.Id))).ShouldBe(204);
        var connected = (await Task.WhenAll(connecting)).OfType<HubListener>().Append(before).ToList();

        await Task.WhenAll(connected.Select(c => c.WaitUntilClosedAsync()));
        foreach (var connection in connected)
            await connection.DisposeAsync();
    }

    private async Task<(Account Account, Device Phone)> NewAccountAsync(string login)
    {
        var account = await world.Host.RegisterAccountAsync(login);
        return (account, await world.Host.RegisterDeviceAsync(account, "Phone"));
    }

    private static async Task<HubListener?> TryConnectAsync(Caller caller)
    {
        try
        {
            return await HubListener.ConnectAsync(caller);
        }
        // refused, or closed before the handshake ended
        catch (Exception exception) when (exception is not OperationCanceledException || !TestContext.Current.CancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
