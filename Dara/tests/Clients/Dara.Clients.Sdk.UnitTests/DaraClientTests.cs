using System.Text.Json;
using Dara.Clients.Sdk.Api.Http;
using Dara.Clients.Sdk.Configuration;
using Dara.Clients.Sdk.Events.Session;
using Dara.Clients.Sdk.Plugins.Runtime;
using Dara.Contracts.Errors;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;
using Dara.Testing;

namespace Dara.Clients.Sdk.UnitTests;

public class DaraClientTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // an app that shows the plugins again at this event would show those of a session that is over
    [Fact]
    public async Task HandlerOfTheEndOfTheSessionSeesNoPlugins()
    {
        using var folder = new TemporaryFolder();
        var isRevoked = false;
        await using var server = new LoopbackServer(request => Answer(request, isRevoked));
        await using var client = Client(server, folder);
        Assert.True((await client.LoginAsync("code", Token)).Succeeded);
        client.SyncPlugins();
        await Eventually.WaitUntilAsync(() => client.Plugins.Count == 1, "the manifest");
        IReadOnlyList<InstallationView>? shown = null;
        client.EventRaised += clientEvent =>
        {
            if (clientEvent is SessionEnded { Code: IdentityErrorCodes.RefreshRevoked })
                shown = client.Plugins;
        };

        isRevoked = true;
        await Assert.ThrowsAsync<DaraApiException>(() => client.Api.Installations.GetManifestAsync(Token));

        Assert.NotNull(shown);
        Assert.Empty(shown);
    }

    [Fact]
    public async Task ClientMayBeDisposedTwice()
    {
        using var folder = new TemporaryFolder();
        await using var server = new LoopbackServer(request => Answer(request, isRevoked: false));
        var client = Client(server, folder);
        Assert.True((await client.LoginAsync("code", Token)).Succeeded);

        await client.DisposeAsync();
        await client.DisposeAsync();
    }

    private static DaraClient Client(LoopbackServer server, TemporaryFolder folder) =>
        new(new DaraClientOptions(new Uri($"http://127.0.0.1:{server.Port}/"), folder.Path));

    // the hub and the file of the plugin are missing, the rest works until the session is revoked
    private static byte[] Answer(string request, bool isRevoked)
    {
        var path = request.Split(' ')[1];
        if (isRevoked)
            return Json("401 Unauthorized", new { code = IdentityErrorCodes.RefreshRevoked, detail = "revoked" });
        if (path == AuthRoutes.ClientLogin)
            return Json("200 OK", new AuthTokensResponse("access", DateTime.UtcNow.AddHours(1), "refresh", DateTime.UtcNow.AddDays(1), Guid.NewGuid(), Guid.NewGuid()));
        if (path == InstallationRoutes.Manifest)
            return Json("200 OK", new ListResponse<ManifestEntryResponse>(
                [new ManifestEntryResponse(Guid.NewGuid(), "Lamp", Guid.NewGuid(), new string('a', 64), null, null, false, [])]));
        return LoopbackServer.Answer("404 Not Found");
    }

    private static byte[] Json<T>(string status, T body) =>
        LoopbackServer.Answer(status, JsonSerializer.Serialize(body, JsonSerializerOptions.Web), "Content-Type: application/json\r\n");
}
