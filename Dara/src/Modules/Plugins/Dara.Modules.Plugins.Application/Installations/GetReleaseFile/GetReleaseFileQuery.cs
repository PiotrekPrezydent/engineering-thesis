using Dara.BuildingBlocks.Application.Queries;

namespace Dara.Modules.Plugins.Application.Installations.GetReleaseFile;

// for the client device: the file of a release by its hash, only when the hash is the target release or the installed
// (confirmed) release of an installation of this client; null for any other hash or a file that is missing
public record GetReleaseFileQuery(Guid ClientId, string Hash) : IQuery<byte[]?>;
