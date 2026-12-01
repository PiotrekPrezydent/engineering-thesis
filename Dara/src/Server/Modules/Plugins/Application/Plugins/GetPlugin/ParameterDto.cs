using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

public record ParameterDto(string Name, TypeDescription Type, bool IsRequired, string? DefaultJson, string Description, ParameterBindingDto? Binding);
