using Dara.Server.Modules.Plugins.Domain.Plugins;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

public record ParameterBindingDto(Guid VariableId, BindingMode Mode);
