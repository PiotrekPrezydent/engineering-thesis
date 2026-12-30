using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeleteUnusedReleaseFile;

// queued when a release was not saved, but a server may already have its file: the file goes unless a saved release has it
internal record DeleteUnusedReleaseFileCommand(Guid ServerId, string FileKey) : ICommand;
