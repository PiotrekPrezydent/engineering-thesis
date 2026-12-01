using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

public record VariableDto(Guid Id, string Key, TypeDescription Type, string DefaultJson);
