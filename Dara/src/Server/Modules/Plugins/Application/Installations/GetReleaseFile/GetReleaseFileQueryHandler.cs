using Dara.Server.BuildingBlocks.Application.Queries;
using Dara.Server.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Server.Modules.Plugins.Application.Files;
using Dara.Server.Modules.Plugins.Domain.Common;
using Dara.Server.Modules.Plugins.Domain.PluginInstallations;
using Dara.Server.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetReleaseFile;

public class GetReleaseFileQueryHandler : IQueryHandler<GetReleaseFileQuery, byte[]?>
{
    private readonly IReadModel _readModel;
    private readonly IPluginFileStore _files;

    public GetReleaseFileQueryHandler(IReadModel readModel, IPluginFileStore files)
    {
        _readModel = readModel;
        _files = files;
    }

    public async Task<byte[]?> HandleAsync(GetReleaseFileQuery query)
    {
        // the store accepts only a sha-256 in hex, so any other text is an unknown hash
        if (query.Hash.Length != 64 || !query.Hash.All(Uri.IsHexDigit))
        {
            return null;
        }

        var clientId = new ClientId(query.ClientId);
        var installations = await _readModel
            .Query<PluginInstallation>()
            .Where(i => i.ClientId == clientId)
            .ToListAsync();

        var pluginIds = installations.Select(i => i.PluginId).Distinct().ToList();
        var plugins = await _readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .Where(p => pluginIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var isTarget = installations.Any(i =>
            plugins.TryGetValue(i.PluginId, out var plugin)
            && plugin.FindRelease(i.TargetReleaseId) is { } release
            && string.Equals(release.Hash, query.Hash, StringComparison.OrdinalIgnoreCase));
        if (!isTarget)
        {
            return null;
        }

        await using var stream = await _files.OpenAsync(query.Hash);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);

        return buffer.ToArray();
    }
}
