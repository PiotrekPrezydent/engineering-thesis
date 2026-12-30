using Dara.Api.Authorization;
using Dara.Api.Problems;
using Dara.Contracts.Plugins.Routes;
using Dara.Modules.Plugins.Application;
using Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetReleaseFile;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

namespace Dara.Api.Modules.Plugins.Endpoints;

// the .dll of a release for the device, by its sha-256; the module gives it only for the target or the installed release
// of an installation of the acting client, so there is no permission filter. The key of the storage server never leaves
// the module
public static class PluginFileEndpoints
{
    public static IEndpointRouteBuilder MapPluginFileEndpoints(this IEndpointRouteBuilder app)
    {
        var files = app.MapGroup(PluginFileRoutes.Prefix);

        files.MapGet(PluginFileRoutes.FileTemplate, GetReleaseFileAsync);

        return app;
    }

    // any other hash 404; a file on the server that differs from the release 502, a server that does not answer 503
    private static async Task<Results<FileStreamHttpResult, ProblemHttpResult>> GetReleaseFileAsync(string hash, ActingClient acting,
        IPluginsModule plugins)
    {
        var normalized = hash.ToLowerInvariant();
        var file = await plugins.ExecuteQueryAsync<GetReleaseFileQuery, Stream?>(new GetReleaseFileQuery(acting.ClientId, normalized));
        if (file is null)
            return ApiProblems.NotFound();

        // the result sends the checked copy and disposes it
        return TypedResults.Stream(file, "application/octet-stream", entityTag: new EntityTagHeaderValue($"\"{normalized}\""));
    }
}
