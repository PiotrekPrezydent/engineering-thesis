using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.InternalCommands.DeletePluginFiles;

// queued after a plugin was removed: its release files go from its file storage server. Not ordered with the scans of the
// server, so a server that does not answer retries this alone and holds back no scan or import
internal record DeletePluginFilesCommand(Guid PluginId) : ICommand;
