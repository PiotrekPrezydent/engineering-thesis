using Dara.Server.BuildingBlocks.Application.Commands;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Application.Plugins.DefineVariable;

public record DefineVariableCommand(Guid PluginId, string Key, TypeDescription Type, string DefaultJson) : ICommand<Guid>;
