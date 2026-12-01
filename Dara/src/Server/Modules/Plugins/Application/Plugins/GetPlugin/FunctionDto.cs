using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Application.Plugins.GetPlugin;

public record FunctionDto(string Name, string Description, IReadOnlyList<ParameterDto> Parameters, TypeDescription? Returns);
