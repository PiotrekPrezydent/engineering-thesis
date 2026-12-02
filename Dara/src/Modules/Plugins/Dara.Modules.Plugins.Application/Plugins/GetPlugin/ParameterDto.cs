using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Application.Plugins.GetPlugin;

public record ParameterDto(string Name, TypeDescription Type, bool IsRequired, string? DefaultJson, string Description, ParameterBindingDto? Binding);
