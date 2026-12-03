using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Installations.DownloadReleaseFile;

// for the client device: the file of a release by its hash, only when the hash is the target release or the installed
// (confirmed) release of an installation of this client; null for any other hash or a file the server does not have.
// A command, because a file whose bytes match the hash marks its release as validated
public record DownloadReleaseFileCommand(Guid ClientId, string Hash) : ICommand<byte[]?>;
