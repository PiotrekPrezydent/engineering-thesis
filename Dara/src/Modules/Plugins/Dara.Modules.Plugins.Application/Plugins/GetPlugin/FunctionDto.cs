using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Application.Plugins.GetPlugin;

public record FunctionDto(string Name, string Description, IReadOnlyList<ParameterDto> Parameters, TypeDescription? Returns);
