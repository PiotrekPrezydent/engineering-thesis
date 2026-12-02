using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Application.Plugins.DefineVariable;

public record DefineVariableCommand(Guid PluginId, string Key, TypeDescription Type, string DefaultJson) : ICommand<Guid>;
