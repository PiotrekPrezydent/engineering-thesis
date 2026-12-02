using Dara.Modules.Plugins.Domain.Plugins;

namespace Dara.Modules.Plugins.Application.Plugins.GetPlugin;

public record ParameterBindingDto(Guid VariableId, BindingMode Mode);
