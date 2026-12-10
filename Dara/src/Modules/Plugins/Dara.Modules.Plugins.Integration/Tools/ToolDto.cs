using Dara.Modules.Plugins.Integration.Types;

namespace Dara.Modules.Plugins.Integration.Tools;

// one method as the model may see it; the installation of the event and the method key (Class.Method) identify the tool
public record ToolDto(string MethodKey, string Description, IReadOnlyList<ToolParameterDto> Parameters, TypeDto? Returns);
