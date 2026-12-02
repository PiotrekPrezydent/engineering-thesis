using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.AddPlugin;

public record AddPluginCommand(Guid CollectionId, string Name, byte[] Assembly) : ICommand<Guid>;
