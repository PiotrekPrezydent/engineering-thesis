using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeleteUnusedReleaseFile;

// queued after a command failed that had sent a release file to a server: the file goes unless a saved release has it
public record DeleteUnusedReleaseFileCommand(Guid ServerId, string FileKey) : ICommand;
