using Dara.Server.BuildingBlocks.Application.Commands;

namespace Dara.Server.Modules.Plugins.Application.Plugins.ChangePluginDetails;

public record ChangePluginDetailsCommand(Guid PluginId, string Name, string? Description) : ICommand;
