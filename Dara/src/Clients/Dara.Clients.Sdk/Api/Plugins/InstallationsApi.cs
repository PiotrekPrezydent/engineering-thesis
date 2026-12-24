using Dara.Clients.Sdk.Api.Http;
using Dara.Contracts.Http;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Routes;

namespace Dara.Clients.Sdk.Api.Plugins;

// the plugin installations of the caller: installing, the consent to an update and the settings, and what the device
// reads (the manifest) and reports back (confirm, failure)
public sealed class InstallationsApi
{
    private readonly DaraHttpClient _http;

    internal InstallationsApi(DaraHttpClient http)
    {
        _http = http;
    }

    public Task<ListResponse<InstallationResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<InstallationResponse>>(InstallationRoutes.Installations, cancellationToken);
    }

    // the installations of this client with the target and the installed release and, per method, the default and the
    // fixed values of the settings (merged by the server)
    public Task<ListResponse<ManifestEntryResponse>> GetManifestAsync(CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<ListResponse<ManifestEntryResponse>>(InstallationRoutes.Manifest, cancellationToken);
    }

    public Task<InstallationResponse> GetAsync(Guid installationId, CancellationToken cancellationToken = default)
    {
        return _http.GetAsync<InstallationResponse>(InstallationRoutes.Installation(installationId), cancellationToken);
    }

    public Task<CreatedResponse> InstallAsync(Guid pluginId, CancellationToken cancellationToken = default)
    {
        return _http.SendForAsync<CreatedResponse>(HttpMethod.Post, InstallationRoutes.Installations,
            new InstallPluginRequest(pluginId), cancellationToken);
    }

    // the consent to an update: the release and the documentation the client is to have from now on
    public Task ChangeTargetAsync(Guid installationId, Guid targetReleaseId, Guid targetDocumentationId,
        CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Patch, InstallationRoutes.Installation(installationId),
            new ChangeInstallationTargetRequest(targetReleaseId, targetDocumentationId), cancellationToken);
    }

    // the whole list, a setting that is not here is removed
    public Task ChangeSettingsAsync(Guid installationId, IReadOnlyList<InstallationSettingRequest> settings,
        CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Put, InstallationRoutes.Settings(installationId),
            new ChangeInstallationSettingsRequest(settings), cancellationToken);
    }

    public Task UninstallAsync(Guid installationId, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Delete, InstallationRoutes.Installation(installationId), null, cancellationToken);
    }

    // the client downloaded the release, checked the sha-256 of the file and loaded it
    public Task ConfirmAsync(Guid installationId, Guid releaseId, string hash, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, InstallationRoutes.Confirm(installationId),
            new ConfirmInstallationRequest(releaseId, hash), cancellationToken);
    }

    // the target release could not be downloaded, checked or loaded
    public Task ReportFailureAsync(Guid installationId, Guid releaseId, string reason, CancellationToken cancellationToken = default)
    {
        return _http.SendAsync(HttpMethod.Post, InstallationRoutes.Failure(installationId),
            new ReportInstallationFailureRequest(releaseId, reason), cancellationToken);
    }
}
