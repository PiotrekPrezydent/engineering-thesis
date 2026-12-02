using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Application.Plugins.GetPlugin;

public record VariableDto(Guid Id, string Key, TypeDescription Type, string DefaultJson);
