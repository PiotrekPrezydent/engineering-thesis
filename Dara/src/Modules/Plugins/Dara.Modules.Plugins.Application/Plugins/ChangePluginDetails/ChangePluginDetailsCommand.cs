using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Plugins.ChangePluginDetails;

public record ChangePluginDetailsCommand(Guid PluginId, string Name, string? Description) : ICommand;
