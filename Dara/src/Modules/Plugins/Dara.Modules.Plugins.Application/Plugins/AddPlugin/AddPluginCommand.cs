using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.AddPlugin;

// CreatorId: the account that adds the plugin and owns it; the creator of the collection when none is given
public record AddPluginCommand(Guid CollectionId, string Name, byte[] Assembly, Guid? CreatorId = null) : ICommand<Guid>;
