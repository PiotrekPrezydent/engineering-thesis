using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Application.Plugins.Commands.AddPlugin;

// the owner is the account of the caller; without a server the plugin goes to the default one, which is open to every
// account; returns the id of the plugin
public record AddPluginCommand(
    Guid? ServerId,
    Guid OwnerId,
    string Name,
    string? Description,
    byte[] Assembly,
    IReadOnlyList<MethodDocumentation>? Documentation) : ICommand<Guid>;
