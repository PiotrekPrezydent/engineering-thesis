using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.PluginInstallations.Queries.GetReleaseFile;

// for the client device: the file of a release by its hash, only when the hash is of the target or the confirmed release of
// an installation of this client; null for any other hash or a file the server does not have. The caller disposes the
// stream, a checked copy that is never the whole file in memory
public record GetReleaseFileQuery(Guid ClientId, string Hash) : IQuery<Stream?>;
