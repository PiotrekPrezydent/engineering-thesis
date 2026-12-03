using System.Security.Cryptography;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Plugins.Application.Files;
using Dara.Modules.Plugins.Domain.Common;
using Dara.Modules.Plugins.Domain.PluginInstallations;
using Dara.Modules.Plugins.Domain.Plugins;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Plugins.Application.Installations.DownloadReleaseFile;

public class DownloadReleaseFileCommandHandler : ICommandHandler<DownloadReleaseFileCommand, byte[]?>
{
    private readonly IReadModel _readModel;
    private readonly IPluginRepository _plugins;
    private readonly ReleaseFileStorage _files;

    public DownloadReleaseFileCommandHandler(IReadModel readModel, IPluginRepository plugins, ReleaseFileStorage files)
    {
        _readModel = readModel;
        _plugins = plugins;
        _files = files;
    }

    public async Task<byte[]?> HandleAsync(DownloadReleaseFileCommand command)
    {
        // a release hash is a sha-256 in hex, so any other text is an unknown hash
        if (command.Hash.Length != 64 || !command.Hash.All(Uri.IsHexDigit))
        {
            return null;
        }

        var hash = command.Hash.ToLowerInvariant();
        var clientId = new ClientId(command.ClientId);
        var installations = await _readModel
            .Query<PluginInstallation>()
            .Where(i => i.ClientId == clientId)
            .ToListAsync();

        // the installed release too: a client that restarts during an update loads it until the target is confirmed
        var pluginIds = installations.Select(i => i.PluginId).Distinct().ToList();
        var owned = await _readModel
            .Query<Plugin>()
            .Include(p => p.Releases)
            .Where(p => pluginIds.Contains(p.Id))
            .ToListAsync();
        var releaseIds = installations
            .SelectMany(i => new[] { i.TargetReleaseId, i.InstalledReleaseId })
            .OfType<PluginReleaseId>()
            .ToHashSet();
        var match = owned
            .SelectMany(p => p.Releases.Select(r => (PluginId: p.Id, Release: r)))
            .FirstOrDefault(m => releaseIds.Contains(m.Release.Id) && m.Release.Hash == hash);
        if (match.Release is null)
        {
            return null;
        }

        // the tracked aggregate, so only the date of the release is saved; the plugin has no concurrency token and the
        // update touches one column of one release row, so a parallel edit of the plugin keeps its own changes
        var release = (await _plugins.GetByIdAsync(match.PluginId)).FindRelease(match.Release.Id)!;

        var file = await _files.ReadAsync(release);
        if (file is null)
        {
            return null;
        }

        // a changed file never reaches the client and leaves the date of the last good check
        var actual = Convert.ToHexStringLower(SHA256.HashData(file));
        if (actual != release.Hash)
        {
            throw new ReleaseFileMismatchException(release.Hash, actual, file.LongLength);
        }

        release.MarkValidated(DateTime.UtcNow);

        return file;
    }
}
