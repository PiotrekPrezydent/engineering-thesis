using Dara.Modules.Plugins.Integration.Types;

namespace Dara.Modules.Plugins.Integration.Tools;

// fixed and hidden parameters are left out; default json is the c# default, null when the installation sets the default,
// because values of settings never leave the module
public record ToolParameterDto(string Name, string Description, TypeDto Type, bool IsRequired, string? DefaultJson);
