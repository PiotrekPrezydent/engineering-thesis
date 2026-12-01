using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.AddPlugin;

public record AddPluginCommand(Guid CollectionId, string Name, byte[] Assembly) : ICommand<Guid>;
