using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Api.IntegrationTests.Hosting;

// PanelId is the main client of the account
public sealed record Account(Guid Id, string Login, Guid PanelId, Caller Panel);

public sealed record Device(Guid Id, string Name, AuthTokensResponse Tokens, Caller Caller)
{
    // what an app of the device does: it installs the plugin, reads its manifest and confirms the release
    public async Task<(Guid InstallationId, ManifestEntryResponse Release)> InstallAsync(Guid pluginId)
    {
        var installationId = (await Caller.CreateAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(pluginId))).Id;
        return (installationId, await ConfirmAsync(installationId));
    }

    // the second half: an installation made from the panel waits for it
    public async Task<ManifestEntryResponse> ConfirmAsync(Guid installationId)
    {
        var release = (await Caller.GetAsync<ListResponse<ManifestEntryResponse>>(InstallationRoutes.Manifest)).Items
            .Single(e => e.PluginInstallationId == installationId);
        (await Caller.PostAsync(InstallationRoutes.Confirm(installationId), new ConfirmInstallationRequest(release.ReleaseId, release.ReleaseHash))).ShouldBe(204);
        return release;
    }
}
