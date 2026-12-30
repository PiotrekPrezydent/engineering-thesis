using Dara.Clients.Web.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Clients.Web.Api.Plugins;

// the plugin installations of one client (actAs, else the acting client): list, install, consent to an update,
// settings, uninstall; the manifest, the confirmation and the failure belong to the client that runs plugins
public sealed class InstallationsApi(PanelHttp http)
{
    public Task<ApiResult<List<InstallationResponse>>> GetListAsync(Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetListAsync<InstallationResponse>(InstallationRoutes.Installations, cancellation, actAs);

    public Task<ApiResult<InstallationResponse>> GetAsync(Guid installationId, Guid? actAs = null, CancellationToken cancellation = default)
        => http.GetAsync<InstallationResponse>(InstallationRoutes.Installation(installationId), cancellation, actAs);

    // 409 client_cannot_host_plugins, client_not_ready, plugin_already_installed
    public Task<ApiResult<CreatedResponse>> InstallAsync(Guid pluginId, Guid? actAs = null, CancellationToken cancellation = default)
        => http.PostAsync<CreatedResponse>(InstallationRoutes.Installations, new InstallPluginRequest(pluginId), cancellation, actAs);

    // the consent to an update of a plugin of another account: another release or only another documentation
    public Task<ApiResult> ChangeTargetAsync(Guid installationId, Guid targetReleaseId, Guid targetDocumentationId, Guid? actAs = null,
        CancellationToken cancellation = default)
        => http.PatchAsync(InstallationRoutes.Installation(installationId), new ChangeInstallationTargetRequest(targetReleaseId, targetDocumentationId), cancellation, actAs);

    // the whole list of settings; 400 when a value does not fit the type of its parameter
    public Task<ApiResult> ChangeSettingsAsync(Guid installationId, IReadOnlyList<InstallationSettingRequest> settings, Guid? actAs = null,
        CancellationToken cancellation = default)
        => http.PutAsync(InstallationRoutes.Settings(installationId), new ChangeInstallationSettingsRequest(settings), cancellation, actAs);

    public Task<ApiResult> UninstallAsync(Guid installationId, Guid? actAs = null, CancellationToken cancellation = default)
        => http.DeleteAsync(InstallationRoutes.Installation(installationId), cancellation, actAs);
}
