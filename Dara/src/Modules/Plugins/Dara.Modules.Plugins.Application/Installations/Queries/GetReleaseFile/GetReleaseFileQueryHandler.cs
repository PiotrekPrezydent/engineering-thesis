using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Releases;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Installations.Queries.GetReleaseFile;

public class GetReleaseFileQueryHandler : IQueryHandler<GetReleaseFileQuery, byte[]?>
{
    private readonly IReadModel _readModel;
    private readonly ReleaseFileStorage _files;

    public GetReleaseFileQueryHandler(IReadModel readModel, ReleaseFileStorage files)
    {
        _readModel = readModel;
        _files = files;
    }

    public async Task<byte[]?> HandleAsync(GetReleaseFileQuery query)
    {
        var hash = query.Hash.ToLowerInvariant();
        var clientId = new ClientId(query.ClientId);
        var installations = await _readModel.Query<PluginInstallation>().Where(i => i.SubscriberId == clientId).ToListAsync();

        // the confirmed release too: a client that restarts during an update loads it until the target is confirmed
        var releaseIds = installations
            .SelectMany(i => new[] { i.TargetReleaseId, i.InstalledReleaseId })
            .OfType<PluginReleaseId>()
            .Distinct()
            .ToList();
        var releases = await _readModel.Query<PluginRelease>().Where(r => releaseIds.Contains(r.Id) && r.Hash == hash).ToListAsync();

        // two plugins may have the same file, any of them will do
        var release = releases.FirstOrDefault();
        if (release is null)
        {
            return null;
        }

        var pluginId = installations.First(i => i.TargetReleaseId == release.Id || i.InstalledReleaseId == release.Id).PluginId;
        var plugin = await _readModel.Query<Plugin>().SingleAsync(p => p.Id == pluginId);

        var file = await _files.ReadAsync(plugin, release);
        if (file is null)
        {
            return null;
        }

        // a changed file never reaches the client
        var actual = Convert.ToHexStringLower(SHA256.HashData(file));
        if (actual != release.Hash)
        {
            throw new ReleaseFileMismatchException(release.Hash, actual, file.LongLength);
        }

        return file;
    }
}
